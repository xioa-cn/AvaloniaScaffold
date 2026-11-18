using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using Scaffold.Common.Utils.Repository.Domain;
using SqlSugar;

namespace Scaffold.Common.Utils.Repository.Infrastructure;

/// <summary>把仓储方法转换为 SqlSugar 的查询或写命令。查询立即取得结果（Query 除外），增删改延迟到提交时执行。</summary>
public class Repository<TContext, T>(TContext context)
    : SimpleClient<T>(context.Database), IRepository<TContext, T> where TContext : AppDbContext where T : class, new() {
    public ISugarQueryable<T> Query() => AsQueryable();

    public async ValueTask<T?> FindAsync(object[] keyValues, CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(keyValues);
        if (keyValues.Length != 1 || keyValues[0] is null) throw new ArgumentException("需要单个非空主键。", nameof(keyValues));
        cancellationToken.ThrowIfCancellationRequested();
        // InSingleAsync 使用实体映射中的主键，而不是假设每张表的主键都叫 Id。
        return await Query().InSingleAsync(keyValues[0]);
    }

    public async Task<T?> FirstOrDefaultAsync(Expression<Func<T, bool>> predicate,
        CancellationToken cancellationToken = default) {
        cancellationToken.ThrowIfCancellationRequested();
        return await Query().Where(predicate).FirstAsync();
    }

    private ISugarQueryable<T> Filter(Expression<Func<T, bool>>? predicate) =>
        predicate is null ? Query() : Query().Where(predicate);

    public Task<bool> AnyAsync(Expression<Func<T, bool>>? predicate = null,
        CancellationToken cancellationToken = default) {
        cancellationToken.ThrowIfCancellationRequested();
        return Filter(predicate).AnyAsync();
    }

    public Task<int> CountAsync(Expression<Func<T, bool>>? predicate = null,
        CancellationToken cancellationToken = default) {
        cancellationToken.ThrowIfCancellationRequested();
        return Filter(predicate).CountAsync();
    }

    public async Task<PagedResult<T>> GetPageAsync(int pageNumber, int pageSize,
        Func<ISugarQueryable<T>, ISugarQueryable<T>> orderBy,
        Expression<Func<T, bool>>? predicate = null, CancellationToken cancellationToken = default) {
        ArgumentOutOfRangeException.ThrowIfLessThan(pageNumber, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(pageSize, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(pageSize, 1000);
        // Skip 指跳过的行数：第 1 页跳过 0 行，第 2 页跳过 pageSize 行。checked 防止超大页码溢出。
        var offset = checked((pageNumber - 1) * pageSize);
        var total = await CountAsync(predicate, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var items = await orderBy(Filter(predicate)).Skip(offset).Take(pageSize).ToListAsync();
        return new PagedResult<T>(items, total, pageNumber, pageSize);
    }

    public void Add(T entity) {
        ArgumentNullException.ThrowIfNull(entity);
        // 验证与插入都在工作单元执行此委托时发生。Required、MaxLength 不会在 Add 调用时抛出验证错误。
        context.Enqueue(async () => {
            Validator.ValidateObject(entity, new ValidationContext(entity), true);
            return await context.Database.Insertable(entity).ExecuteCommandIdentityIntoEntityAsync() ? 1 : 0;
        });
    }

    void IRepository<TContext, T>.Update(T entity) {
        ArgumentNullException.ThrowIfNull(entity);
        context.Enqueue(() => {
            Validator.ValidateObject(entity, new ValidationContext(entity), true);
            return context.Database.Updateable(entity).ExecuteCommandAsync();
        });
    }

    public void Remove(T entity) {
        ArgumentNullException.ThrowIfNull(entity);
        context.Enqueue(() => context.Database.Deleteable(entity).ExecuteCommandAsync());
    }

    public void AddRange(IEnumerable<T> entities) => Array.ForEach(Snapshot(entities), Add);
    public void RemoveRange(IEnumerable<T> entities) => Array.ForEach(Snapshot(entities), Remove);

    /// <summary>先固定集合并检查空元素，避免枚举到一半出错却已经登记一部分命令。此处不复制实体本身。</summary>
    private static T[] Snapshot(IEnumerable<T> entities) {
        var snapshot = entities.ToArray();
        if (snapshot.Any(entity => entity is null)) throw new ArgumentException("实体集合不能包含 null。", nameof(entities));
        return snapshot;
    }
}