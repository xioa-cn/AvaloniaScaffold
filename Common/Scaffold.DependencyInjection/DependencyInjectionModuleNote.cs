using Scaffold.Common.Package.Books;

namespace Scaffold.DependencyInjection;

public class DependencyInjectionModuleNote : IScaffoldModuleNote {
    public string Name { get; } = "DI 容器";
    public string Description { get; } = "用于容器注入基础模块";
}