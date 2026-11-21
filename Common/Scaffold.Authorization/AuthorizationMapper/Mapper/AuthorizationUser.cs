using System.ComponentModel.DataAnnotations;
using SqlSugar;
using Scaffold.Common.Utils.Repository;

namespace Scaffold.Authorization.AuthorizationMapper.Mapper;

/// <summary>账户表映射。账号的唯一性由数据库索引保证；显示名不作为登录标识。</summary>
[DbSetModel(PropertyName = "Users")]
[SugarIndex("IX_AuthorizationUser_Account", nameof(Account), OrderByType.Asc, true)]
[SugarTable("AuthorizationUser", "授权用户账户表")]
public class AuthorizationUser : AuthorizationMapperBase {
    /// <summary>登录账号。即使两个请求同时新增相同账号，唯一索引也会拒绝重复写入。</summary>
    [Required, MaxLength(64)]
    [SugarColumn(ColumnDescription = "登录账号，不能重复")]
    public string Account { get; set; } = string.Empty;
    /// <summary>原样保存的登录密码；沿用旧列名以兼容现有数据库。</summary>
    [Required, MaxLength(256)]
    [SugarColumn(ColumnName = "PasswordHash", ColumnDescription = "登录密码（明文）")]
    public string Password { get; set; } = string.Empty;
    /// <summary>界面上显示的用户名。</summary>
    [Required, MaxLength(64)]
    [SugarColumn(ColumnDescription = "用户显示名称")]
    public string Name { get; set; } = string.Empty;
    /// <summary>对应等级表的 Level，不是等级表的 Id。权限查询还会检查等级定义是否存在。</summary>
    [SugarColumn(ColumnDescription = "用户权限等级，对应 AuthorizationGrade.Level")]
    public int Level { get; set; }
}
