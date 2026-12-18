using System.Security.Cryptography;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.Authorization.AuthorizationMapper;
using Scaffold.Authorization.AuthorizationMapper.Mapper;
using Scaffold.Authorization.AuthorizationMapper.Services;
using Scaffold.Authorization.Utils;

namespace ScaffoldCommon.Test;

public sealed class AuthorizationPasswordTest : IDisposable {
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");
    private readonly ServiceProvider _root;
    private readonly IServiceScope _scope;
    private readonly AuthorizationDbContext _db;
    private readonly AuthorizationUserService _users;

    public AuthorizationPasswordTest() {
        _root = new ServiceCollection().AddAuthorizationMapper($"Data Source={_path};Pooling=False")
            .BuildServiceProvider(validateScopes: true);
        _scope = _root.CreateScope();
        _db = _scope.ServiceProvider.GetRequiredService<AuthorizationDbContext>();
        _users = _scope.ServiceProvider.GetRequiredService<AuthorizationUserService>();
        _db.EnsureSqliteSchema();
        _db.Database.Insertable(new AuthorizationGrade { Name = "操作员", Level = 2 }).ExecuteCommand();
    }

    [Fact]
    public async Task RegistrationApprovalAndProfileChangesPreserveExactPassword() {
        const string first = "  测试'$42  ";
        const string next = "signup-v1$ordinary";
        Assert.True(await _users.RegisterAsync("operator", first));
        var registered = await _db.Users.FirstAsync();
        Assert.Equal(first, registered.Password);
        Assert.False(await _users.SignInAsync("operator", first));

        Assert.True(await _users.SaveAsync(registered.Id, registered.Account, "操作员", 2, ""));
        Assert.False(await _users.SignInAsync("operator", first.Trim()));
        Assert.True(await _users.SignInAsync("operator", first));
        Assert.Equal(ProfileSaveResult.CredentialMismatch, await _users.UpdateProfileAsync(null, "wrong", next));
        Assert.Equal(ProfileSaveResult.Saved, await _users.UpdateProfileAsync(null, first, next));
        Assert.Equal(ProfileSaveResult.Saved, await _users.UpdateProfileAsync("新名称", next, null));
        Assert.Equal(next, (await _db.Users.FirstAsync()).Password);
        Assert.False(await _users.SignInAsync("operator", first));
        Assert.True(await _users.SignInAsync("operator", next));
    }

    [Fact]
    public async Task AdminCreateAndResetStorePlainText() {
        Assert.True(await _users.SaveAsync(null, "operator", "操作员", 2, "初始密码"));
        var user = await _db.Users.FirstAsync();
        Assert.Equal("初始密码", user.Password);
        Assert.True(await _users.SaveAsync(user.Id, user.Account, user.Name, user.Level, "新密码"));
        Assert.Equal("新密码", (await _db.Users.FirstAsync()).Password);
        Assert.False(await _users.SignInAsync(user.Account, "初始密码"));
        Assert.True(await _users.SignInAsync(user.Account, "新密码"));
    }

    [Theory]
    [InlineData("signup-v1$")]
    [InlineData("pbkdf2-sha256$600000$")]
    public async Task ExistingHashStillVerifiesUntilPasswordChange(string prefix) {
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2("old", salt, 600000, HashAlgorithmName.SHA256, 32);
        var stored = prefix + Convert.ToBase64String(salt) + "$" + Convert.ToBase64String(hash);
        await _db.Database.Insertable(new AuthorizationUser {
            Account = "operator", Name = "操作员", Level = 2, Password = stored
        }).ExecuteCommandAsync();
        Assert.False(await _users.SignInAsync("operator", stored));
        Assert.True(await _users.SignInAsync("operator", "old"));
        Assert.Equal(ProfileSaveResult.Saved, await _users.UpdateProfileAsync(null, "old", "new"));
        Assert.Equal("new", (await _db.Users.FirstAsync()).Password);
    }

    public void Dispose() {
        Online.Shared.SignOut();
        _scope.Dispose();
        _root.Dispose();
        File.Delete(_path);
    }
}
