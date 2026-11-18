using Scaffold.Authorization.AuthorizationMapper.Mapper;
using Scaffold.Common.Utils.Repository.Domain;
using Scaffold.Common.Utils.Repository.Infrastructure;

namespace Scaffold.Authorization.AuthorizationMapper.Repositories;

public interface IAuthorizationGradeRepository : IRepository<AuthorizationDbContext, AuthorizationGrade> {
    /// <summary>按业务等级值检查定义是否存在，不按自增主键查找。</summary>
    Task<bool> ExistsByLevelAsync(int level, CancellationToken cancellationToken = default);
}

public sealed class AuthorizationGradeRepository(AuthorizationDbContext context)
    : Repository<AuthorizationDbContext, AuthorizationGrade>(context), IAuthorizationGradeRepository {
    public Task<bool> ExistsByLevelAsync(int level, CancellationToken cancellationToken = default) =>
        AnyAsync(grade => grade.Level == level, cancellationToken);
}
