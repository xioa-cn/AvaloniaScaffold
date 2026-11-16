using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Scaffold.Common.Utils.Repository.Domain;

namespace Scaffold.Common.Utils.Repository.Infrastructure;

/// <summary>EF Core 泛型仓储，可直接使用，也可继承并扩展业务查询。</summary>
/// <remarks>不拥有或释放注入的上下文，不自动提交变更；上下文由当前 DI 作用域管理。</remarks>
public class Repository<TContext, T> : IRepository<TContext, T> where TContext : AppDbContext where T : class {
    /// <summary>当前作用域的共享工作单元上下文。</summary>
    protected TContext Context { get; }

    /// <summary>当前实体集合。</summary>
    protected DbSet<T> Entities { get; }

    /// <summary>创建仓储，实体类型必须已经在上下文模型中定义。</summary>
    public Repository(TContext context) {
        ArgumentNullException.ThrowIfNull(context);
        Context = context;
        Entities = context.Set<T>();
    }

    /// <inheritdoc />
    public virtual IQueryable<T> Query(bool tracking = false)
        => tracking ? Entities.AsTracking() : Entities.AsNoTracking();

    /// <inheritdoc />
    public virtual ValueTask<T?> FindAsync(object[] keyValues, CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(keyValues);
        if (keyValues.Length == 0 || keyValues.Any(value => value is null))
            throw new ArgumentException("主键集合不能为空，且不能包含 null；复合主键需按模型顺序提供。", nameof(keyValues));
        cancellationToken.ThrowIfCancellationRequested();
        return Entities.FindAsync(keyValues, cancellationToken);
    }

    /// <inheritdoc />
    public virtual Task<T?> FirstOrDefaultAsync(Expression<Func<T, bool>> predicate,
        CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(predicate);
        return Query().FirstOrDefaultAsync(predicate, cancellationToken);
    }

    /// <inheritdoc />
    public virtual Task<bool> AnyAsync(Expression<Func<T, bool>>? predicate = null,
        CancellationToken cancellationToken = default)
        => Filter(predicate).AnyAsync(cancellationToken);

    /// <inheritdoc />
    public virtual Task<int> CountAsync(Expression<Func<T, bool>>? predicate = null,
        CancellationToken cancellationToken = default)
        => Filter(predicate).CountAsync(cancellationToken);

    /// <inheritdoc />
    public virtual async Task<PagedResult<T>> GetPageAsync(int pageNumber, int pageSize,
        Func<IQueryable<T>, IOrderedQueryable<T>> orderBy,
        Expression<Func<T, bool>>? predicate = null, CancellationToken cancellationToken = default) {
        ArgumentOutOfRangeException.ThrowIfLessThan(pageNumber, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(pageSize, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(pageSize, 1000);
        ArgumentNullException.ThrowIfNull(orderBy);
        var offset = ((long)pageNumber - 1) * pageSize;
        if (offset > int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(pageNumber), "分页偏移量超出 LINQ Skip 支持的范围。");

        var query = Filter(predicate);
        var orderedQuery = orderBy(query) ?? throw new InvalidOperationException("排序委托不能返回 null。");
        var totalCount = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var items = await orderedQuery.Skip((int)offset).Take(pageSize)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return new PagedResult<T>(items, totalCount, pageNumber, pageSize);
    }

    /// <inheritdoc />
    public virtual void Add(T entity) {
        ArgumentNullException.ThrowIfNull(entity);
        Entities.Add(entity);
    }

    /// <inheritdoc />
    public virtual void AddRange(IEnumerable<T> entities) => Entities.AddRange(Snapshot(entities));

    /// <inheritdoc />
    public virtual void Update(T entity) {
        ArgumentNullException.ThrowIfNull(entity);
        Entities.Update(entity);
    }

    /// <inheritdoc />
    public virtual void Remove(T entity) {
        ArgumentNullException.ThrowIfNull(entity);
        Entities.Remove(entity);
    }

    /// <inheritdoc />
    public virtual void RemoveRange(IEnumerable<T> entities) => Entities.RemoveRange(Snapshot(entities));

    private IQueryable<T> Filter(Expression<Func<T, bool>>? predicate)
        => predicate is null ? Query() : Query().Where(predicate);

    private static T[] Snapshot(IEnumerable<T> entities) {
        ArgumentNullException.ThrowIfNull(entities);
        var snapshot = entities.ToArray();
        if (snapshot.Any(entity => entity is null))
            throw new ArgumentException("实体集合不能包含 null。", nameof(entities));
        return snapshot;
    }
}