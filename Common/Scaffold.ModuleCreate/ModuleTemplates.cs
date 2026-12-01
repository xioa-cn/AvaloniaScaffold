namespace Scaffold.ModuleCreate;

internal static class ModuleTemplates {
    public static string Module(string name, string type) => $$"""
        using Microsoft.Extensions.DependencyInjection;
        using Scaffold.Common.Package.Startup;
        using Scaffold.DependencyInjection.Attributes;
        using Scaffold.DiProvider.Attributes;
        using Scaffold.DiProvider.Gen;
        using Scaffold.Mvvm.Module;
        using Scaffold.Mvvm.Mvvm;
        using Scaffold.Mvvm.Navigation;

        namespace Scaffold.Modules.{{name}};

        [DependencyGraph(RelativePath = "./DependencyGraph.md")]
        [LanguageDetection(Source = "Locales", Instance = true, Generator = "{{type}}Lang")]
        [SingletonModule]
        [ModuleName("{{name}}", GeneratorClassName = "{{type}}Cfg")]
        public partial class {{type}} : global::Scaffold.Mvvm.Module.ScaffoldModule {
            public override void StartupCommand(StartupCommand? command = null) { }

            public override void RegisterTypes(IServiceCollection servicesCollection) {
                servicesCollection.Add{{type}}();
            }

            [RouterGen(typeof(INavigationService), {{(name.Contains('.') ? "\"" + ModuleWriter.DefaultClassName(name) + "\"" : type + "Cfg.Module")}})]
            [RouteRegister(RegisterType = typeof(INavigationService), RegisterMethod = "Register{{type}}Routes")]
            public override void OnInitialized(IServiceProvider containerProvider) {
                _ = {{type}}Lang.Instance;
                containerProvider.GetRequiredService<INavigationService>().Register{{type}}Routes();
            }

            public override void OnShutdown() { }
        }
        """;

    public static string Icon(string name, string type) => $$"""
        using Avalonia.Media;
        using Scaffold.Mvvm.Desktops;

        namespace Scaffold.Modules.{{name}};

        public partial class {{type}} : INavIcon {
            public Geometry? Icon(string navKeyed) => navKeyed == {{type}}Cfg.Module
                ? Geometry.Parse("M3,5 H9 L11,7 H21 V19 H3 Z")
                : null;
        }
        """;
}
