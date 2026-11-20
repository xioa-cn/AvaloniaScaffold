using Scaffold.Authorization.AuthorizationMapper.Repositories;
using Scaffold.Authorization.AuthorizationMapper.Mapper;
using Scaffold.Common.Utils.Repository.Domain;

namespace Scaffold.Authorization.AuthorizationMapper.Services;

/// <summary>使用调用方作用域中的用户仓储、等级仓储和工作单元执行授权操作。</summary>
public sealed class AuthorizationPermissionService(IAuthorizationUserRepository users,
    IAuthorizationGradeRepository grades, IUnitOfWork<AuthorizationDbContext> unitOfWork, AuthorizationDbContext context) : IAuthorizationPermissionService {
    public Task<List<AuthorizationGrade>> ListGradesAsync() => grades.Query().OrderBy(grade => grade.Level).ToListAsync();

    public async Task<bool> UpdateGradeAsync(int id, string name, string? description) {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var grade = await grades.FindAsync([id]);
        if (grade == null) return false;
        grade.Name = name;
        grade.Description = description;
        grades.Update(grade);
        return await unitOfWork.SaveChangesAsync() > 0;
    }

    public async Task<bool> DeleteUnusedGradeAsync(int id) => await context.Database.Ado.ExecuteCommandAsync("""
        DELETE FROM AuthorizationGrade WHERE Id = @id AND NOT EXISTS
        (SELECT 1 FROM AuthorizationUser WHERE AuthorizationUser.Level = AuthorizationGrade.Level)
        """, new SqlSugar.SugarParameter("@id", id)) > 0;

    /// <inheritdoc />
    public async Task<AuthorizationGrade> CreateGradeAsync(int level, string name, string? description = null,
        CancellationToken cancellationToken = default) {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var grade = new AuthorizationGrade { Level = level, Name = name, Description = description };
        // Add 此刻只登记操作；SaveChangesAsync 才执行 INSERT，并把数据库分配的 Id 写回 grade。
        grades.Add(grade);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return grade;
    }

    /// <inheritdoc />
    public async Task SetUserGradeAsync(int userId, int level, CancellationToken cancellationToken = default) {
        var user = await users.FindAsync([userId], cancellationToken)
            ?? throw new KeyNotFoundException($"用户 {userId} 不存在。");
        if (!await grades.ExistsByLevelAsync(level, cancellationToken))
            throw new KeyNotFoundException($"权限等级 {level} 不存在。");
        if (user.Level == level) return;

        // 查询结果没有 EF 式变更跟踪。只给属性赋值不会更新数据库，必须显式登记 Update。
        user.Level = level;
        users.Update(user);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc />
    public Task<bool> HasGradeAsync(int userId, int level, CancellationToken cancellationToken = default) =>
        users.HasGradeAsync(userId, level, cancellationToken);
}
