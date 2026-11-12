using Scaffold.Common.Package.Books;

namespace Scaffold.Common.Package;

public class PackageModuleNote : IScaffoldModuleNote {
    public string Name { get; } = "基础包模块";
    public string Description { get; } = "Nuget 包管理模块 理论上讲所有包都应在这里配置";
}