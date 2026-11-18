using System.Linq.Expressions;
using Scaffold.Common.Utils.Repository.Infrastructure;
using SqlSugar;

namespace Scaffold.Common.Utils.Repository.Domain;

/// <summary>一个数据库中一种实体的仓储。查询读取已入库数据，写入先排队，由同作用域工作单元统一提交。</summary>
public interface IRepository<TContext, T> where TContext : AppDbContext where T : class, new() {
    /// <summary>创建延迟执行的 SqlSugar 查询；可继续追加 Where、OrderBy 等条件，调用 ToListAsync 等终结方法才读取结果。</summary>
    ISugarQueryable<T> Query();
    /// <summary>按映射的主键查一行，未找到返回 null。参数虽为数组，当前实现只支持一个非空主键。</summary>
    ValueTask<T?> FindAsync(object[] keyValues, CancellationToken cancellationToken = default);
    /// <summary>读取满足条件的一行，未匹配返回 null；需要确定“第一行”顺序时请通过 Query 显式排序。</summary>
    Task<T?> FirstOrDefaultAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default);
    /// <summary>判断是否存在匹配行；不传条件表示检查表是否非空。尚未提交的新增实体不会被查到。</summary>
    Task<bool> AnyAsync(Expression<Func<T, bool>>? predicate = null, CancellationToken cancellationToken = default);
    /// <summary>在数据库端按条件计数；不传条件时统计全表，不需要把实体读到内存。</summary>
    Task<int> CountAsync(Expression<Func<T, bool>>? predicate = null, CancellationToken cancellationToken = default);

    /// <summary>页码从 1 开始，每页 1～1000 条。先查总数，再读取指定页；并发写入时两次结果可能不属于同一快照。</summary>
    /// <remarks>orderBy 用来追加排序，建议以主键作为最终排序键，避免同值行的顺序不确定。</remarks>
    Task<PagedResult<T>> GetPageAsync(int pageNumber, int pageSize,
        Func<ISugarQueryable<T>, ISugarQueryable<T>> orderBy,
        Expression<Func<T, bool>>? predicate = null, CancellationToken cancellationToken = default);

    /// <summary>登记新增；提交时验证属性并执行 INSERT，自增主键回填到传入的对象。</summary>
    void Add(T entity);
    /// <summary>先检查整个集合，再逐条登记新增，并非一条批量插入 SQL。</summary>
    void AddRange(IEnumerable<T> entities);
    /// <summary>登记按主键更新实体。不是只更新刚修改的属性，不要用只填了部分属性的对象覆盖整行。</summary>
    void Update(T entity);
    /// <summary>登记按主键删除；不提交工作单元，就不会执行删除命令。</summary>
    void Remove(T entity);
    /// <summary>先检查整个集合，再逐条登记删除，与同一上下文的其他写入一起提交。</summary>
    void RemoveRange(IEnumerable<T> entities);
}