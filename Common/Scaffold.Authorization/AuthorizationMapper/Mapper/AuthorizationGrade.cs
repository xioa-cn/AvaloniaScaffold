using System.ComponentModel.DataAnnotations;
using SqlSugar;
using Scaffold.Common.Utils.Repository;

namespace Scaffold.Authorization.AuthorizationMapper.Mapper;

/// <summary>一个可分配的权限等级。DbSetModel 供项目生成器发现实体，SugarTable 指定实际表名，SugarIndex 的最后一个参数表示唯一索引。</summary>
[DbSetModel(PropertyName = "Grades")]
[SugarIndex("IX_AuthorizationGrade_Level", nameof(Level), OrderByType.Asc, true)]
[SugarTable("AuthorizationGrade", "权限等级定义表")]
public class AuthorizationGrade : AuthorizationMapperBase {
    /// <summary>业务等级值，用户通过这个值关联等级，而不是通过等级记录的自增 Id。</summary>
    [SugarColumn(ColumnDescription = "业务等级值，不能重复")]
    public int Level { get; set; }
    /// <summary>等级显示名。Required、MaxLength 在仓储执行写入前参与对象验证。</summary>
    [Required, MaxLength(64)]
    [SugarColumn(ColumnDescription = "等级显示名称")]
    public string Name { get; set; } = string.Empty;
    /// <summary>可选说明。string? 表示 C# 允许 null，SugarColumn 则告诉 Code First 数据库列也允许 NULL。</summary>
    [MaxLength(512)]
    [SugarColumn(IsNullable = true, ColumnDescription = "等级说明，可为空")]
    public string? Description { get; set; }
}
