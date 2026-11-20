using Scaffold.Authorization.AuthorizationMapper.Mapper;

namespace Scaffold.Authorization.AuthorizationMapper.Services;

/// <summary>授权模块的业务入口；调用方不需要自己打开连接、创建仓储或提交事务。</summary>
public interface IAuthorizationPermissionService {
    Task<List<AuthorizationGrade>> ListGradesAsync();
    Task<bool> UpdateGradeAsync(int id, string name, string? description);
    Task<bool> DeleteUnusedGradeAsync(int id);

    /// <summary>新增一个等级定义，成功后返回带自增主键的实体。重复的业务等级值会触发唯一索引错误。</summary>
    Task<AuthorizationGrade> CreateGradeAsync(int level, string name, string? description = null,
        CancellationToken cancellationToken = default);

    /// <summary>按用户主键分配已定义的业务等级；用户已是该等级时不执行更新。</summary>
    /// <exception cref="KeyNotFoundException">用户不存在，或指定的等级值尚未定义。</exception>
    Task SetUserGradeAsync(int userId, int level, CancellationToken cancellationToken = default);

    /// <summary>判断用户是否恰好具有指定等级，不是“大于等于”。用户不存在或等级定义缺失时都返回 false。</summary>
    Task<bool> HasGradeAsync(int userId, int level, CancellationToken cancellationToken = default);
}
