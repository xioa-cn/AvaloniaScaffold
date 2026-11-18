using Scaffold.Common.Utils.Repository.Infrastructure;
using Scaffold.Common.Utils.Repository;
using SqlSugar;

namespace Scaffold.Authorization.AuthorizationMapper;

/// <summary>授权数据库的一次工作会话。同一服务作用域内，用户和等级仓储共用此实例。</summary>
/// <param name="connectionString">SQLite 连接字符串；相对文件路径以进程工作目录为准。</param>
/// <remarks>partial 的另一部分由生成器提供：编译时搜集继承 AuthorizationMapperBase 且启用 DbSetModel 的实体，
/// 生成查询属性、InitializeTables 和实体类型清单；仓储由依赖注入层注册。</remarks>
[DbSetMapper(typeof(AuthorizationMapperBase), Entity = DbEntityEnum.SqlSugarCodeFirst)]
public sealed partial class AuthorizationDbContext(string connectionString) : AppDbContext(new ConnectionConfig {
    ConnectionString = connectionString,
    DbType = DbType.Sqlite,
    MoreSettings = new ConnMoreSettings { SqliteCodeFirstEnableDescription = true },
    // 主键、自增等映射从实体上的 SugarColumn 读取，而不是根据属性名猜测。
    InitKeyType = InitKeyType.Attribute,
    // 让 SqlSugar 管理连接开关；事务仍由发起方明确提交或回滚。
    IsAutoCloseConnection = true
});
