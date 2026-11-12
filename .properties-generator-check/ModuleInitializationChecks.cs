using Microsoft.Extensions.DependencyInjection;
using Scaffold.Common.Package.Startup;
using Scaffold.DependencyInjection.Extensions;
using Scaffold.Mvvm.Module;

internal static class ModuleInitializationChecks {
    public static void Run() {
        ExpectInvalid(() => new ServiceCollection().BuildChildServiceProvider("unopened"));
        Console.WriteLine("PASS ChildRequiresRoot");

        var events = new List<string>();
        var keys = new[] { new ContainerModule("first", "Alpha"), new ContainerModule("second", "Beta") };
        var command = new StartupCommand(new[] { "--test" });
        var alpha = new ProbeModule("Alpha", events, keys);
        var beta = new ProbeModule("Beta", events, keys);
        using (var root = BuildRoot(keys, new() { ["Alpha"] = alpha, ["Beta"] = beta }, command)) {
            if (!ReferenceEquals(root, root.UseModule())) { throw new Exception("Fluent root was not preserved"); }
            var expected = new[] { "Alpha.Startup", "Beta.Startup", "Alpha.Register", "Beta.Register", "Alpha.Initialized", "Beta.Initialized" };
            if (!events.SequenceEqual(expected) || !ReferenceEquals(alpha.Command, command) || !ReferenceEquals(beta.Command, command)) {
                throw new Exception("Lifecycle order or startup arguments mismatch");
            }
            var first = ScaffoldDiCollection.ServiceProvider("first")!;
            var second = ScaffoldDiCollection.ServiceProvider("second")!;
            if (ReferenceEquals(first, second) || first.GetRequiredService<Marker>().Name != "Alpha" ||
                second.GetRequiredService<Marker>().Name != "Beta" || root.GetService<Marker>() is not null) {
                throw new Exception("Module containers are not isolated");
            }
            ExpectInvalid(() => new ServiceCollection().BuildChildServiceProvider("first"));
            if (!ReferenceEquals(first, ScaffoldDiCollection.ServiceProvider("first"))) { throw new Exception("Existing child was overwritten"); }
            ((IDisposable)first).Dispose();
            ((IDisposable)second).Dispose();
        }
        Console.WriteLine("PASS ModuleLifecycleAndContainerIsolation");
        Console.WriteLine("PASS AllChildrenAvailableBeforeInitialization");
        Console.WriteLine("PASS DuplicateChildRejected");

        events.Clear();
        keys = new[] { new ContainerModule("one", "Shared"), new ContainerModule("two", "Shared") };
        var shared = new ProbeModule("Shared", events, keys);
        using (var root = BuildRoot(keys, new() { ["Shared"] = shared })) {
            root.UseModule();
            var first = ScaffoldDiCollection.ServiceProvider("one")!;
            var second = ScaffoldDiCollection.ServiceProvider("two")!;
            if (ReferenceEquals(first.GetRequiredService<Marker>(), second.GetRequiredService<Marker>()) ||
                shared.Command is not null || events.Count != 6) { throw new Exception("Repeated module containers failed"); }
            ((IDisposable)first).Dispose();
            ((IDisposable)second).Dispose();
        }
        Console.WriteLine("PASS SameModuleSeparateContainersAndOptionalArguments");

        events.Clear();
        keys = new[] { new ContainerModule("valid", "Alpha"), new ContainerModule("missing", "Missing") };
        using (var root = BuildRoot(keys, new() { ["Alpha"] = alpha })) {
            ExpectInvalid(() => root.UseModule());
            if (events.Count != 0) { throw new Exception("Callbacks ran before module validation completed"); }
        }
        Console.WriteLine("PASS MissingModuleFailsBeforeCallbacks");

        keys = new[] { new ContainerModule("duplicate", "Alpha"), new ContainerModule("duplicate", "Alpha") };
        using (var root = BuildRoot(keys, new() { ["Alpha"] = alpha })) {
            ExpectInvalid(() => root.UseModule());
            if (events.Count != 0) { throw new Exception("Duplicate container triggered callbacks"); }
        }
        Console.WriteLine("PASS DuplicateConfigurationRejected");

        using (var root = BuildRoot(Array.Empty<ContainerModule>(), new())) {
            if (!ReferenceEquals(root, root.UseModule())) { throw new Exception("Empty module list failed"); }
        }
        Console.WriteLine("PASS EmptyModules");

        using (var root = BuildRoot(Array.Empty<ContainerModule>(), new(), selectModules: false)) {
            ExpectInvalid(() => root.UseModule());
        }
        using (var root = new ServiceCollection().BuildServiceProvider()) {
            ExpectInvalid(() => root.UseModule());
        }
        Console.WriteLine("PASS InitializationPrerequisites");
    }

    private static ServiceProvider BuildRoot(IReadOnlyList<ContainerModule> containers,
        Dictionary<string, ScaffoldModule> modules, StartupCommand? command = null, bool selectModules = true) {
        var projectModule = new ProjectModule();
        projectModule.LocatorModule(modules);
        var services = SharedRegionChecks.CreateParentServices();
        services.AddSingleton(projectModule);
        services.AddSingleton(new UsingModuleKeys(containers));
        if (command is not null) { services.AddSingleton(command); }
        var root = (ServiceProvider)services.BuildServiceProviderAndOpenChild();
        if (selectModules) { root.BuildUsingModules(); }
        return root;
    }

    private static void ExpectInvalid(Action action) {
        try { action(); } catch (InvalidOperationException) { return; }
        throw new Exception("Expected InvalidOperationException");
    }

    private sealed record Marker(string Name);

    private sealed class ProbeModule(string name, List<string> events, IReadOnlyList<ContainerModule> containers) : ScaffoldModule {
        public StartupCommand? Command { get; private set; }

        public override void StartupCommand(StartupCommand? command = null) {
            Command = command;
            events.Add(name + ".Startup");
        }

        public override void RegisterTypes(IServiceCollection servicesCollection) {
            events.Add(name + ".Register");
            servicesCollection.AddSingleton(new Marker(name));
        }

        public override void OnInitialized(IServiceProvider containerProvider) {
            foreach (var container in containers) {
                if (ScaffoldDiCollection.ServiceProvider(container.ContainerName) is null) {
                    throw new Exception("Child missing during OnInitialized");
                }
            }
            if (containerProvider.GetRequiredService<Marker>().Name != name) { throw new Exception("Wrong module provider"); }
            events.Add(name + ".Initialized");
        }

        public override void OnShutdown() { }
    }
}
