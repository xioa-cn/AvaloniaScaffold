using Microsoft.Extensions.DependencyInjection;
using Scaffold.Authorization.AuthorizationMapper;
using Scaffold.Authorization.AuthorizationMapper.Mapper;
using Scaffold.Authorization.AuthorizationMapper.Services;
using Scaffold.Common.Utils.Repository.Domain;

var path = Path.Combine(Path.GetTempPath(), $"authorization-smoke-{Guid.NewGuid():N}.db");
try {
    await using var provider = new ServiceCollection().AddAuthorizationMapper($"Data Source={path};Pooling=False")
        .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    await using var scope = provider.CreateAsyncScope();
    var context = scope.ServiceProvider.GetRequiredService<AuthorizationDbContext>();
    context.EnsureSqliteSchema();
    foreach (var (table, index) in new[] { ("AuthorizationUser", "IX_AuthorizationUser_Account"), ("AuthorizationGrade", "IX_AuthorizationGrade_Level") }) {
        if (context.Database.Ado.GetInt($"SELECT count(*) FROM pragma_index_list('{table}') WHERE name='{index}' AND [unique]=1") != 1)
            throw new Exception($"Missing unique index: {index}");
    }
    var service = scope.ServiceProvider.GetRequiredService<IAuthorizationPermissionService>();
    if (context.Database.Ado.GetString("SELECT Description FROM AuthorizationSchemaComment WHERE TableName='AuthorizationUser' AND ColumnName=''") != "授权用户账户表" ||
        context.Database.Ado.GetInt("SELECT count(*) FROM AuthorizationSchemaComment WHERE TableName IN ('AuthorizationUser','AuthorizationGrade')") != 11 ||
        !context.Database.Ado.GetString("SELECT sql FROM sqlite_schema WHERE name='AuthorizationUser'").Contains("/*登录账号，不能重复*/"))
        throw new Exception("授权表或字段的中文备注未写入数据库");
    var grade = await service.CreateGradeAsync(5, "Smoke");
    if (!await context.Grades.AnyAsync(item => item.Id == grade.Id)) throw new Exception("Generated grade repository cannot find saved grade");
    var users = scope.ServiceProvider.GetRequiredService<IRepository<AuthorizationDbContext, AuthorizationUser>>();
    var user = new AuthorizationUser { Account = "test", Name = "Test", PasswordHash = "not-a-login" };
    users.Add(user);
    if (await context.Users.AnyAsync()) throw new Exception("Write was not deferred");
    await context.SaveChangesAsync();
    context.EnsureSqliteSchema();
    await service.SetUserGradeAsync(user.Id, 5);
    if (grade.Id < 1 || user.Id < 1 || !await service.HasGradeAsync(user.Id, 5) || await service.HasGradeAsync(user.Id, 2))
        throw new Exception("Authorization check failed");
    Console.WriteLine("Authorization SQLite smoke passed");
} finally {
    File.Delete(path);
}
