using Scaffold.Authorization.AuthorizationMapper.Repositories;
using Scaffold.Authorization.AuthorizationMapper.Mapper;
using Scaffold.Common.Utils.Repository.Domain;

namespace Scaffold.Authorization.AuthorizationMapper.Services;

/// <summary>使用调用方作用域中的用户仓储、等级仓储和工作单元执行授权操作。</summary>
public sealed class AuthorizationPermissionService(IAuthorizationUserRepository users,
    IAuthorizationGradeRepository grades, IUnitOfWork<AuthorizationDbContext> unitOfWork, IAuthorizationGradeService gradeService) : IAuthorizationPermissionService {
    public Task<List<AuthorizationGrade>> ListGradesAsync() => gradeService.ListGradesAsync();

    public Task<bool> UpdateGradeAsync(int id, string name, string? description) => gradeService.UpdateGradeAsync(id, name, description);

    public Task<bool> DeleteUnusedGradeAsync(int id) => gradeService.DeleteUnusedGradeAsync(id);

    /// <inheritdoc />
    public Task<AuthorizationGrade> CreateGradeAsync(int level, string name, string? description = null,
        CancellationToken cancellationToken = default) => gradeService.CreateGradeAsync(level, name, description, cancellationToken);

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
