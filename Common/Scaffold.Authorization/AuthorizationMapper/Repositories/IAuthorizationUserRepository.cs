using Scaffold.Authorization.AuthorizationMapper.Mapper;
using Scaffold.Common.Utils.Repository.Domain;
using Scaffold.Common.Utils.Repository.Infrastructure;
using SqlSugar;

namespace Scaffold.Authorization.AuthorizationMapper.Repositories;

public interface IAuthorizationUserRepository : IRepository<AuthorizationDbContext, AuthorizationUser> {
    /// <summary>仅当用户的等级匹配且等级定义仍存在时返回 true。</summary>
    Task<bool> HasGradeAsync(int userId, int level, CancellationToken cancellationToken = default);
}

public class AuthorizationUserRepository(AuthorizationDbContext context)
    : Repository<AuthorizationDbContext, AuthorizationUser>(context),
        IAuthorizationUserRepository {
    public Task<bool> HasGradeAsync(int userId, int level, CancellationToken cancellationToken = default) =>
        AnyAsync(user => user.Id == userId && user.Level == level &&
            SqlFunc.Subqueryable<AuthorizationGrade>().Where(grade => grade.Level == user.Level).Any(), cancellationToken);
}