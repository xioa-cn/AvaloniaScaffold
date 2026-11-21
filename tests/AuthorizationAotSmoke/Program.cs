using Microsoft.Extensions.DependencyInjection;
using Scaffold.Authorization.AuthorizationMapper;
using Scaffold.Authorization.AuthorizationMapper.Mapper;
using Scaffold.Authorization.AuthorizationMapper.Services;
using Scaffold.Common.Utils.Repository.Domain;
using Scaffold.DependencyInjection.Shared;
using Scaffold.Configuration.Settings;

var path = Path.Combine(Path.GetTempPath(), $"authorization-smoke-{Guid.NewGuid():N}.db");
try {
    var options = new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true };
    var parentServices = new ServiceCollection().AddAuthorizationMapperWithChildren(_ => new AuthorizationSetting { ConnectionString = $"Data Source={path};Pooling=False" });
    await using var provider = parentServices.AddSharedService().BuildServiceProvider(options);
    await using var child = SharedServiceCollection.Instance.AddToChild(new ServiceCollection(), provider).BuildServiceProvider(options);
    await using var scope = child.CreateAsyncScope();
    var gradeService = scope.ServiceProvider.GetRequiredService<IAuthorizationGradeService>();
    if ((await gradeService.ListGradesAsync()).Count != 0) throw new Exception("Expected an empty grade list");
    var initial = await gradeService.CreateGradeAsync(12, "Initial", null);
    if (!await gradeService.UpdateGradeAsync(initial.Id, "Renamed", null) ||
        !(await gradeService.ListGradesAsync()).Any(row => row.Id == initial.Id && row.Name == "Renamed") ||
        !await gradeService.DeleteUnusedGradeAsync(initial.Id)) throw new Exception("Grade service CRUD failed");
    await using var parentScope = provider.CreateAsyncScope();
    if (ReferenceEquals(scope.ServiceProvider.GetRequiredService<IAuthorizationPermissionService>(), parentScope.ServiceProvider.GetRequiredService<IAuthorizationPermissionService>()))
        throw new Exception("父子容器不应共享作用域服务实例");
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
    var accounts = scope.ServiceProvider.GetRequiredService<AuthorizationUserService>();
    const string password = " Smoke-Pass ";
    if (!await accounts.SaveAsync(null, "login", "Login", 5, password)) throw new Exception("Account creation failed");
    var saved = (await accounts.ListAsync()).Single();
    if (saved.GradeName != "Smoke" || (await context.Users.FirstAsync(row => row.Id == saved.Id)).Password != password ||
        !await accounts.SaveAsync(saved.Id, "login", "Edited", 5, "") || !await accounts.SignInAsync("login", password) ||
        await accounts.SignInAsync("login", password.Trim()) || !await accounts.DeleteAsync(saved.Id))
        throw new Exception("Account CRUD or password comparison failed");
    var user = new AuthorizationUser { Account = "test", Name = "Test", Password = "not-a-login" };
    users.Add(user);
    if (await context.Users.AnyAsync()) throw new Exception("Write was not deferred");
    await context.SaveChangesAsync();
    context.EnsureSqliteSchema();
    await service.SetUserGradeAsync(user.Id, 5);
    if (grade.Id < 1 || user.Id < 1 || !await service.HasGradeAsync(user.Id, 5) || await service.HasGradeAsync(user.Id, 2))
        throw new Exception("Authorization check failed");
    Console.WriteLine("Authorization SQLite smoke passed");
    if (await service.DeleteUnusedGradeAsync(grade.Id)) throw new Exception("Assigned grade was deleted");
    var unused = await service.CreateGradeAsync(6, "Temporary", "Before edit");
    if (!await service.UpdateGradeAsync(unused.Id, "Updated", "After edit") ||
        !(await service.ListGradesAsync()).Any(item => item.Id == unused.Id && item.Level == 6 && item.Name == "Updated" && item.Description == "After edit"))
        throw new Exception("Grade update or list failed");
    if (!await service.DeleteUnusedGradeAsync(unused.Id) || (await service.ListGradesAsync()).Any(item => item.Id == unused.Id))
        throw new Exception("Unused grade was not deleted");
    Console.WriteLine("Permission grade CRUD and assigned-grade protection passed");
} finally {
    File.Delete(path);
}
