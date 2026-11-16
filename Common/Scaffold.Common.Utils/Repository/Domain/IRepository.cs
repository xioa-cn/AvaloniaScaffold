using System.Linq.Expressions;
using Scaffold.Common.Utils.Repository.Infrastructure;

namespace Scaffold.Common.Utils.Repository.Domain;

/// <summary>面向单个实体类型的仓储；写操作只登记变更，由工作单元统一提交。</summary>
/// <typeparam name="T">在数据库上下文模型中配置的实体类型，不限定主键名称或类型。</typeparam>
/// <typeparam name="TContext">目标数据库上下文，允许同一实体类型使用不同数据库。</typeparam>
/// <remarks>
/// 仓储与其上下文均不支持并发操作，也不能跨服务作用域使用。
/// 复杂关联查询、投影和批量操作可通过 Query 组合，避免先加载全部数据再在内存过滤。
/// </remarks>
public interface IRepository<TContext, T> where TContext : AppDbContext where T : class {
    /// <summary>创建延迟执行的查询；默认不跟踪，修改实体时可指定 tracking 为 true。</summary>
    /// <remarks>查询必须在当前作用域释放前完成；此接口明确依赖 EF 查询能力，并非 ORM 无关抽象。</remarks>
    IQueryable<T> Query(bool tracking = false);

    /// <summary>按主键查找并跟踪实体；支持复合主键，键顺序与 EF 模型定义一致。</summary>
    /// <remarks>
    /// 优先返回上下文已跟踪的实体，因此可能返回尚未保存的对象，不保证重新读取数据库或重新检查查询过滤器。
    /// 需要只读查询或严格应用业务过滤条件时，请使用 Query 或 FirstOrDefaultAsync。
    /// </remarks>
    ValueTask<T?> FindAsync(object[] keyValues, CancellationToken cancellationToken = default);

    /// <summary>按条件查找首个实体；默认不跟踪。需要确定顺序时请使用 Query 显式排序。</summary>
    Task<T?> FirstOrDefaultAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default);

    /// <summary>判断数据库中是否存在符合条件的实体；不传条件时判断是否存在任意实体。</summary>
    Task<bool> AnyAsync(Expression<Func<T, bool>>? predicate = null, CancellationToken cancellationToken = default);

    /// <summary>统计数据库中符合条件的实体数量；不包含尚未提交的本地增删。</summary>
    Task<int> CountAsync(Expression<Func<T, bool>>? predicate = null, CancellationToken cancellationToken = default);

    /// <summary>按条件和显式排序分页，页码从 1 开始，每页大小为 1 到 1000；返回不跟踪实体。</summary>
    /// <param name="pageNumber">从 1 开始的页码。</param>
    /// <param name="pageSize">每页数量，最大 1000。</param>
    /// <param name="orderBy">对传入查询排序，必须形成唯一顺序，例如 OrderBy(Name).ThenBy(Id)。</param>
    /// <param name="predicate">可选过滤条件，在数据库分页前执行。</param>
    /// <param name="cancellationToken">取消标记。</param>
    /// <remarks>
    /// 总数与当前页由两个顺序执行的查询获取，并发写入时可能不属于同一快照。
    /// 需要一致快照时由业务层使用提供程序支持的事务隔离级别。
    /// orderBy 只能追加排序，不应替换查询来源或自行添加分页。
    /// </remarks>
    Task<PagedResult<T>> GetPageAsync(int pageNumber, int pageSize,
        Func<IQueryable<T>, IOrderedQueryable<T>> orderBy,
        Expression<Func<T, bool>>? predicate = null, CancellationToken cancellationToken = default);

    /// <summary>登记新增实体及其可达实体图，不立即写入数据库。</summary>
    void Add(T entity);

    /// <summary>登记一批新增实体；序列及其中的元素均不能为 null。</summary>
    void AddRange(IEnumerable<T> entities);

    /// <summary>将实体及其可达实体图交给 EF Update 处理，不立即写入数据库。</summary>
    /// <remarks>
    /// 适用于脱离跟踪的完整实体，可能更新全部可写属性；未设置生成主键的实体可能被视为新增。
    /// 部分字段修改优先使用跟踪查询后赋值；同一上下文不能同时跟踪同一主键的两个不同实例。
    /// </remarks>
    void Update(T entity);

    /// <summary>登记实体删除，不立即写入数据库；级联行为由 EF 模型配置决定。</summary>
    void Remove(T entity);

    /// <summary>登记一批实体删除；序列及其中的元素均不能为 null。</summary>
    void RemoveRange(IEnumerable<T> entities);
}