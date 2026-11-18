using SqlSugar;

namespace Scaffold.Authorization.AuthorizationMapper;

/// <summary>授权实体的公共基类，也是 DbSetMapper 筛选本库实体的依据。仅继承它还不够，具体实体也要标记 DbSetModel。</summary>
public abstract class AuthorizationMapperBase {
    /// <summary>数据库生成的行主键。通过仓储新增时，执行插入命令后才回填到实体，不是调用 Add 时就有值。</summary>
    [SugarColumn(IsPrimaryKey = true, IsIdentity = true, ColumnDescription = "自增主键")]
    public int Id { get; set; }
}
