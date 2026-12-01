namespace Scaffold.Common.Utils.Chain;

/// <summary>
/// 执行者 等级排序
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public class ResponsibilityLevelAttribute : Attribute {
    public ResponsibilityLevelAttribute() {
    }

    public int Level { get; set; }
}