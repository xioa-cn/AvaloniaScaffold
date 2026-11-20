using Scaffold.Authorization.AuthorizationMapper.Mapper;
using Scaffold.Common.Utils.Repository.Domain;
using Scaffold.Common.Utils.Repository.Infrastructure;

namespace Scaffold.Authorization.AuthorizationMapper.Repositories;

public interface IAuthorizationGradeRepository : IRepository<AuthorizationDbContext, AuthorizationGrade> {
    void EnsureSchemaReady();
    Task<bool> DeleteUnusedAsync(int id);
    /// <summary>按业务等级值检查定义是否存在，不按自增主键查找。</summary>
    Task<bool> ExistsByLevelAsync(int level, CancellationToken cancellationToken = default);
}

public sealed class AuthorizationGradeRepository(AuthorizationDbContext context)
    : Repository<AuthorizationDbContext, AuthorizationGrade>(context), IAuthorizationGradeRepository {
    private bool _schemaReady;

    public void EnsureSchemaReady() {
        if (_schemaReady) return;
        if (!context.Database.DbMaintenance.IsAnyTable(nameof(AuthorizationGrade), false) ||
            !context.Database.DbMaintenance.IsAnyTable(nameof(AuthorizationUser), false)) context.EnsureSqliteSchema();
        _schemaReady = true;
    }

    public async Task<bool> DeleteUnusedAsync(int id) => await context.Database.Ado.ExecuteCommandAsync("""
        DELETE FROM AuthorizationGrade WHERE Id = @id AND NOT EXISTS
        (SELECT 1 FROM AuthorizationUser WHERE AuthorizationUser.Level = AuthorizationGrade.Level)
        """, new SqlSugar.SugarParameter("@id", id)) > 0;

    public Task<bool> ExistsByLevelAsync(int level, CancellationToken cancellationToken = default) =>
        AnyAsync(grade => grade.Level == level, cancellationToken);
}
