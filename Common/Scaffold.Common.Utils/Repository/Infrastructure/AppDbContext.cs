using Microsoft.EntityFrameworkCore;

namespace Scaffold.Common.Utils.Repository.Infrastructure;

/// <summary>仓储与泛型工作单元共用的 EF Core 上下文基类。</summary>
/// <remarks>
/// 派生类通过 DbSet 或 OnModelCreating 显式定义实体与映射。
/// 数据库提供程序、连接字符串、迁移与初始化由调用方配置，本类不自动建库或修改数据库结构。
/// 不要注册为单例或跨模块共享实例；每个业务操作创建作用域，同一上下文的异步操作必须顺序 await。
/// </remarks>
public abstract class AppDbContext : DbContext {
    /// <summary>接收派生上下文的 DbContextOptions，由 DI 或调用方提供配置。</summary>
    protected AppDbContext(DbContextOptions options) : base(options) {
    }
}