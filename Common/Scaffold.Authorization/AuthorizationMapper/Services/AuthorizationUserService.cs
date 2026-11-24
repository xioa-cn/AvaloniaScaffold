using Microsoft.Data.Sqlite;
using Scaffold.Authorization.AuthorizationMapper.Mapper;
using Scaffold.Authorization.Utils;
using Scaffold.Authorization.AuthorizationMapper.Repositories;
using SqlSugar;
using System.Security.Cryptography;

namespace Scaffold.Authorization.AuthorizationMapper.Services;

public sealed class UserSummary {
    public int Id { get; set; }
    public string Account { get; set; } = "";
    public string Name { get; set; } = "";
    public int Level { get; set; }
    public string? GradeName { get; set; }
    public string GradeLabel => string.IsNullOrEmpty(GradeName) ? Level.ToString() : $"{GradeName} · {Level}";
}

public enum ProfileSaveResult { Saved, Invalid, CredentialMismatch, AccountUnavailable, SessionChanged }

public sealed class AuthorizationUserService(AuthorizationDbContext context, IAuthorizationGradeRepository grades) {
    private const string LegacyHashPrefix = "pbkdf2-sha256$600000$";
    private const string RegistrationHashPrefix = "signup-v1$";
    internal const int PendingRegistrationLevel = int.MinValue;
    private const int SqliteConstraintUnique = 2067;

    public async Task<bool> RegisterAsync(string account, string password) {
        account = account.Trim();
        if (account.Length is 0 or > 64 || string.Equals(account, Online.SuperuserAccount, StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(password) || password.Length > 256) return false;
        grades.EnsureSchemaReady();
        var encoded = await HashPasswordAsync(password);
        var user = new AuthorizationUser { Account = account, Name = account, Level = PendingRegistrationLevel, Password = encoded };
        try {
            return await context.Database.Insertable(user).ExecuteCommandAsync() == 1;
        } catch (SqliteException ex) when (ex.SqliteExtendedErrorCode == SqliteConstraintUnique) {
            return false;
        }
    }

    private static async Task<string> HashPasswordAsync(string password) {
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = await Task.Run(() => Rfc2898DeriveBytes.Pbkdf2(password, salt, 600000, HashAlgorithmName.SHA256, 32));
        return RegistrationHashPrefix + Convert.ToBase64String(salt) + "$" + Convert.ToBase64String(hash);
    }

    public async Task<bool> SignInAsync(string account, string password) {
        Online.Shared.SignOut();
        if (string.IsNullOrWhiteSpace(account) || string.IsNullOrWhiteSpace(password)) return false;
        grades.EnsureSchemaReady();
        account = account.Trim();
        var user = await context.Users.Where(user => user.Account == account &&
            (user.Account == Online.SuperuserAccount || SqlFunc.Subqueryable<AuthorizationGrade>().Where(grade => grade.Level == user.Level).Any())).FirstAsync();
        if (user == null || user.Level == PendingRegistrationLevel) return false;
        if (!await PasswordMatchesAsync(user.Password, password)) return false;
        var gradeName = await grades.Query().Where(grade => grade.Level == user.Level).Select(grade => grade.Name).FirstAsync();
        Online.Shared.SignIn(new OnlineUser(user.Id, user.Account, user.Name, user.Level) { GradeName = gradeName });
        return true;
    }

    private static async Task<bool> PasswordMatchesAsync(string stored, string password) {
        if (stored.StartsWith(RegistrationHashPrefix, StringComparison.Ordinal)) {
            var parts = stored.Split('$');
            if (parts.Length != 3) return false;
            var salt = Convert.FromBase64String(parts[1]);
            var actual = await Task.Run(() => Rfc2898DeriveBytes.Pbkdf2(password, salt, 600000, HashAlgorithmName.SHA256, 32));
            return CryptographicOperations.FixedTimeEquals(actual, Convert.FromBase64String(parts[2]));
        }
        return !password.StartsWith(LegacyHashPrefix, StringComparison.Ordinal) && stored == password;
    }

    public async Task<ProfileSaveResult> UpdateProfileAsync(string? name, string currentPassword, string? newPassword) {
        var session = Online.Shared.User;
        if (session == null) return ProfileSaveResult.SessionChanged;
        name = name?.Trim();
        if ((name == null) == (newPassword == null) || name?.Length is 0 or > 64 || string.IsNullOrWhiteSpace(currentPassword) ||
            newPassword != null && (newPassword.Length > 256 || string.IsNullOrWhiteSpace(newPassword))) return ProfileSaveResult.Invalid;
        grades.EnsureSchemaReady();
        var user = await context.Users.Where(row => row.Id == session.Id && row.Account == session.Account).FirstAsync();
        if (user == null) return ProfileSaveResult.SessionChanged;
        if (!await PasswordMatchesAsync(user.Password, currentPassword)) return ProfileSaveResult.CredentialMismatch;
        var update = context.Database.Updateable<AuthorizationUser>();
        if (name != null) update = update.SetColumns(row => row.Name == name);
        else {
            var encoded = await HashPasswordAsync(newPassword!);
            update = update.SetColumns(row => row.Password == encoded);
        }
        if (!ReferenceEquals(session, Online.Shared.User)) return ProfileSaveResult.SessionChanged;
        var affected = await update.Where(row => row.Id == session.Id && row.Account == session.Account && row.Password == user.Password).ExecuteCommandAsync();
        if (affected != 1) return ProfileSaveResult.SessionChanged;
        if (name != null && ReferenceEquals(session, Online.Shared.User)) Online.Shared.SignIn(session with { Name = name });
        return ProfileSaveResult.Saved;
    }
    public Task<List<UserSummary>> ListAsync() {
        grades.EnsureSchemaReady();
        return context.Users.WhereIF(!Online.Shared.IsSuperuser, user => user.Account != Online.SuperuserAccount)
            .OrderBy(user => user.Account).OrderBy(user => user.Id)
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
        if (password.StartsWith(LegacyHashPrefix, StringComparison.Ordinal) || password.StartsWith(RegistrationHashPrefix, StringComparison.Ordinal))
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
