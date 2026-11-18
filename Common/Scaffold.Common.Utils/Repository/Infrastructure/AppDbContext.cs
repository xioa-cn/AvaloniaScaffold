using SqlSugar;

namespace Scaffold.Common.Utils.Repository.Infrastructure;

/// <summary>持有一个 SqlSugar 客户端和本作用域的待写队列；不是 EF 上下文，也不会跟踪实体属性的变化。</summary>
public abstract class AppDbContext : IDisposable {
    // 保存的是“提交时执行的操作”，不是 SQL 结果，也不是实体副本。登记后再改原对象会影响待写内容。
    private readonly List<Func<Task<int>>> _pending = [];
    /// <summary>当前数据库客户端。直接通过它执行命令会绕过仓储队列，不会自动等到 SaveChangesAsync。</summary>
    public SqlSugarClient Database { get; }

    /// <summary>在创建客户端前启用 SqlSugar 的 AOT 模式。发布程序还需要保留驱动所需的反射元数据。</summary>
    protected AppDbContext(ConnectionConfig config) {
        StaticConfig.EnableAot = true;
        Database = new SqlSugarClient(config);
    }

    /// <summary>按调用顺序登记一条写操作，同一作用域的不同实体仓储共用此队列。</summary>
    internal void Enqueue(Func<Task<int>> operation) => _pending.Add(operation);

    /// <summary>队列为空直接返回 0，否则开启一个事务，依次执行操作，全部成功后才提交。</summary>
    /// <remarks>令牌在开始前、操作间和提交前检查，不保证能中断已经发出的 SQL。不要并发使用同一个上下文。</remarks>
    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) {
        cancellationToken.ThrowIfCancellationRequested();
        if (_pending.Count == 0) return 0;
        await Database.Ado.BeginTranAsync();
        try {
            var count = 0;
            foreach (var write in _pending) {
                cancellationToken.ThrowIfCancellationRequested();
                count += await write();
            }
            cancellationToken.ThrowIfCancellationRequested();
            await Database.Ado.CommitTranAsync();
            return count;
        } catch {
            await Database.Ado.RollbackTranAsync();
            throw;
        } finally {
            // 一旦进入事务执行阶段，成功或失败都会清空队列。失败后应重新读取并登记，不能直接重复提交。
            _pending.Clear();
        }
    }

    /// <summary>随作用域释放客户端；释放不是提交操作，不会自动保存未提交的变更。</summary>
    public void Dispose() => Database.Dispose();
}
