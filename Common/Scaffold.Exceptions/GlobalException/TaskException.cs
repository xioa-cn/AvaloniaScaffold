using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Exceptions.GlobalException;

public static class TaskException {
    public static IServiceCollection AddTaskException(this IServiceCollection serviceCollection) {
        TaskScheduler.UnobservedTaskException += (s, e) =>
        {
            e.SetObserved();
        };
        return serviceCollection;
    }
}