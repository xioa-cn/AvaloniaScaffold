using Avalonia;
using Avalonia.Markup.Xaml;

namespace Scaffold.Foundation.Views;

public class App : Application {
    public override void Initialize() {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted() {
        base.OnFrameworkInitializationCompleted();
    }
}