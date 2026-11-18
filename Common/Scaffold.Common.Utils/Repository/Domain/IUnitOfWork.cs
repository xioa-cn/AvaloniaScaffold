using Scaffold.Common.Utils.Repository.Infrastructure;

namespace Scaffold.Common.Utils.Repository.Domain;

/// <summary>统一提交同一作用域、同一数据库上下文中所有仓储登记的变更。</summary>
/// <typeparam name="TContext">目标数据库上下文，区分同一容器中的不同数据库。</typeparam>
public interface IUnitOfWork<TContext> where TContext : AppDbContext {
    /// <summary>在同一事务中依序执行待写操作并返回各操作结果之和；队列为空时返回 0。</summary>
    /// <remarks>
    /// 新增按成功插入的实体计数，更新和删除使用命令返回的影响行数。不会自动发现实体属性的修改。
    /// 只提交 TContext 的变更；多个数据库的保存不构成跨库原子事务。
    /// </remarks>
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
