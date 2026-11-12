namespace Scaffold.Common.Package.Books;

/// <summary>
/// 模块描述契约，仅用于声明模块基础信息，不包含任何执行逻辑
/// </summary>
public interface IScaffoldModuleNote {
    /// <summary>模块显示名称</summary>
    string Name { get; }

    /// <summary>模块简介</summary>
    string Description { get; }
}