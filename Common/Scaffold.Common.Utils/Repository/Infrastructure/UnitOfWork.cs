using Scaffold.Common.Utils.Repository.Domain;

namespace Scaffold.Common.Utils.Repository.Infrastructure;

/// <summary>提交指定数据库上下文的变更，与该库仓储共用当前作用域的上下文。</summary>
/// <typeparam name="TContext">目标数据库上下文。</typeparam>
/// <remarks>不创建、释放上下文或提交其他数据库；上下文生命周期由 DI 作用域管理。</remarks>
public sealed class UnitOfWork<TContext> : IUnitOfWork<TContext> where TContext : AppDbContext {
    private readonly TContext _context;

    /// <summary>使用当前作用域内的数据库上下文创建工作单元。</summary>
    public UnitOfWork(TContext context) {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
    }

    /// <inheritdoc />
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        => _context.SaveChangesAsync(cancellationToken);
}
