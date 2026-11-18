using System.ComponentModel.DataAnnotations.Schema;
using Scaffold.Common.Utils.Repository;

namespace Scaffold.Authorization.AuthorizationMapper.Mapper;

/// <summary>
/// 动态权限
/// </summary>
[DbSetModel(IsUsing = true)]
[Table("AuthorizationGrade")]
public class AuthorizationGrade : AuthorizationMapperBase {
    
}