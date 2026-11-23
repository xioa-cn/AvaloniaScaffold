using Scaffold.Authorization.AuthorizationMapper.Mapper;
using Scaffold.Authorization.Utils;
using Scaffold.Authorization.AuthorizationMapper.Repositories;
using SqlSugar;

namespace Scaffold.Authorization.AuthorizationMapper.Services;

public sealed class UserSummary {
    public int Id { get; set; }
    public string Account { get; set; } = "";
    public string Name { get; set; } = "";
    public int Level { get; set; }
    public string? GradeName { get; set; }
    public string GradeLabel => string.IsNullOrEmpty(GradeName) ? Level.ToString() : $"{GradeName} · {Level}";
}

public sealed class AuthorizationUserService(AuthorizationDbContext context, IAuthorizationGradeRepository grades) {
    private const string LegacyHashPrefix = "pbkdf2-sha256$600000$";

    public async Task<bool> SignInAsync(string account, string password) {
        Online.Shared.SignOut();
        if (string.IsNullOrWhiteSpace(account) || string.IsNullOrWhiteSpace(password)) return false;
        grades.EnsureSchemaReady();
        account = account.Trim();
        var user = await context.Users.Where(user => user.Account == account &&
            (user.Account == Online.SuperuserAccount || SqlFunc.Subqueryable<AuthorizationGrade>().Where(grade => grade.Level == user.Level).Any())).FirstAsync();
        if (user == null || password.StartsWith(LegacyHashPrefix, StringComparison.Ordinal) ||
            !string.Equals(user.Password, password, StringComparison.Ordinal)) return false;
        Online.Shared.SignIn(new OnlineUser(user.Id, user.Account, user.Name, user.Level));
        return true;
    }
    public Task<List<UserSummary>> ListAsync() {
        grades.EnsureSchemaReady();
        return context.Users.OrderBy(user => user.Account).OrderBy(user => user.Id)
            .Select(user => new UserSummary {
                Id = user.Id, Account = user.Account, Name = user.Name, Level = user.Level,
                GradeName = SqlFunc.Subqueryable<AuthorizationGrade>().Where(grade => grade.Level == user.Level).Select(grade => grade.Name)
            }).ToListAsync();
    }

    public async Task<bool> SaveAsync(int? id, string account, string name, int level, string password) {
        ArgumentException.ThrowIfNullOrWhiteSpace(account);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        account = account.Trim();
        name = name.Trim();
        if (!Online.Shared.IsSuperuser && account == Online.SuperuserAccount) throw new UnauthorizedAccessException("不能修改保留账户。");
        if (account.Length > 64 || name.Length > 64 || (id == null || password.Length != 0) && string.IsNullOrWhiteSpace(password))
            throw new ArgumentException("Invalid account details.");
        grades.EnsureSchemaReady();
        if (password.StartsWith(LegacyHashPrefix, StringComparison.Ordinal))
            throw new ArgumentException("密码不能以旧版密码哈希标识开头。", nameof(password));
        var database = context.Database;
        var user = new AuthorizationUser { Id = id.GetValueOrDefault(), Account = account, Name = name, Level = level, Password = password };
        await database.Ado.BeginTranAsync();
        try {
            var affected = 0;
            if (await grades.ExistsByLevelAsync(level)) {
                if (id.HasValue) {
                    var update = database.Updateable(user);
                    if (!Online.Shared.IsSuperuser) update = update.Where(row => row.Id == user.Id && row.Account != Online.SuperuserAccount);
                    if (password.Length == 0) update = update.IgnoreColumns(row => row.Password);
                    affected = await update.ExecuteCommandAsync();
                } else {
                    affected = await database.Insertable(user).ExecuteCommandAsync();
                }
            }
            await database.Ado.CommitTranAsync();
            return affected == 1;
        } catch {
            await database.Ado.RollbackTranAsync();
            throw;
        }
    }

    public async Task<bool> DeleteAsync(int id) {
        grades.EnsureSchemaReady();
        return await context.Database.Deleteable<AuthorizationUser>().Where(user => user.Id == id && user.Account != Online.SuperuserAccount).ExecuteCommandAsync() == 1;
    }
}
