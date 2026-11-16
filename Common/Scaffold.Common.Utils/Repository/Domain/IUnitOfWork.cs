using Scaffold.Common.Utils.Repository.Infrastructure;

namespace Scaffold.Common.Utils.Repository.Domain;

/// <summary>统一提交同一作用域、同一数据库上下文中所有仓储登记的变更。</summary>
/// <typeparam name="TContext">目标数据库上下文，区分同一容器中的不同数据库。</typeparam>
public interface IUnitOfWork<TContext> where TContext : AppDbContext {
    /// <summary>保存所有跟踪变更，返回 EF 写入的状态条目数，而不是 SQL 影响行数。</summary>
    /// <remarks>
    /// 由数据库提供程序决定事务支持；不吞掉取消、并发冲突或数据库异常。
    /// 需要跨多次提交的显式事务时，使用具体上下文的 Database.BeginTransactionAsync。
    /// 只提交 TContext 的变更；多个数据库的保存不构成跨库原子事务。
    /// </remarks>
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
