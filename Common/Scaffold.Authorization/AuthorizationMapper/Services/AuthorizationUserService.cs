using System.Security.Cryptography;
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
    public Task<List<UserSummary>> ListAsync() {
        grades.EnsureSchemaReady();
        return context.Database.Ado.SqlQueryAsync<UserSummary>("""
            SELECT u.Id, u.Account, u.Name, u.Level, g.Name AS GradeName
            FROM AuthorizationUser u LEFT JOIN AuthorizationGrade g ON g.Level = u.Level ORDER BY u.Account, u.Id
            """);
    }

    public async Task<bool> SaveAsync(int? id, string account, string name, int level, string password) {
        ArgumentException.ThrowIfNullOrWhiteSpace(account);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        account = account.Trim();
        name = name.Trim();
        if (account.Length > 64 || name.Length > 64 || (id == null || password.Length != 0) && string.IsNullOrWhiteSpace(password))
            throw new ArgumentException("Invalid account details.");
        grades.EnsureSchemaReady();
        string? hash = null;
        if (password.Length != 0) {
            var salt = RandomNumberGenerator.GetBytes(16);
            const int iterations = 600000;
            var digest = await Task.Run(() => Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, 32));
            hash = $"pbkdf2-sha256${iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(digest)}";
        }
        var sql = id.HasValue ? """
            UPDATE AuthorizationUser SET Account=@account, Name=@name, Level=@level, PasswordHash=COALESCE(@hash, PasswordHash)
            WHERE Id=@id AND EXISTS (SELECT 1 FROM AuthorizationGrade WHERE Level=@level)
            """ : """
            INSERT INTO AuthorizationUser (Account,Name,Level,PasswordHash) SELECT @account,@name,@level,@hash
            WHERE EXISTS (SELECT 1 FROM AuthorizationGrade WHERE Level=@level)
            """;
        return await context.Database.Ado.ExecuteCommandAsync(sql, new SugarParameter("@account", account),
            new SugarParameter("@name", name), new SugarParameter("@level", level), new SugarParameter("@hash", hash),
            new SugarParameter("@id", id)) == 1;
    }

    public async Task<bool> DeleteAsync(int id) {
        grades.EnsureSchemaReady();
        return await context.Database.Ado.ExecuteCommandAsync("DELETE FROM AuthorizationUser WHERE Id=@id", new SugarParameter("@id", id)) == 1;
    }
}
