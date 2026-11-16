using Avalonia;

namespace Scaffold.Exceptions.GlobalException;

public static class GlobalException {
    public static void TryGlobalAvalonia(this Application application) {
        application.Dispatcher.UnhandledExceptionFilter += (sender, args) => { };
        application.Dispatcher.UnhandledException += (sender, args) => { };
    }
}