using Avalonia;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.Common.Package.Startup;
using Scaffold.Exceptions.Custom;

namespace Scaffold.DependencyInjection.Build;

public interface IAvaloniaAppBuilderSetup {
    void Configure(AppBuilder builder);
}

public static class AvaloniaApp {
    public static IServiceCollection? CurrentServiceCollection { get; private set; }
    
    public static IServiceCollection CreateApplication<T>(string[]? args = null) where T : Application {
        CurrentServiceCollection = new ServiceCollection();

        if (args != null) {
            CurrentServiceCollection.AddStartupCommands(args);
        }
        
        CurrentServiceCollection.AddSingleton<Application, T>();

        return CurrentServiceCollection;
    }

    public static IServiceCollection CreateApplication<T>(this T app, string[]? args = null) where T : Application {
        CurrentServiceCollection = new ServiceCollection();

        if (args != null) {
            CurrentServiceCollection.AddStartupCommands(args);
        }
        
        CurrentServiceCollection.AddSingleton<Application>(sp => app);

        return CurrentServiceCollection;
    }

    public static IServiceCollection AddStartupCommands(this IServiceCollection serviceCollection, string[] args) {
        serviceCollection.AddSingleton(new StartupCommand(args));
        return serviceCollection;
    }

    public static AppBuilder BuildAvaloniaApp(this IServiceProvider serviceCollection) {
        var application = serviceCollection.GetService<Application>();

        if (application is null) {
            throw new ServiceNotResolvedException(typeof(Application));
        }

        var builder = AppBuilder.Configure(() => application);
        foreach (var setup in serviceCollection.GetServices<IAvaloniaAppBuilderSetup>()) setup.Configure(builder);
        return builder;
    }
}