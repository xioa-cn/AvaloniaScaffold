using System.ComponentModel;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;

namespace Scaffold.Mvvm.Input;

public static class AppExtensions {
    public static AppBuilder UseAppNameBinding<TSource>(this AppBuilder appBuilder, TSource source,
        Func<TSource, string> getName) where TSource : notnull {
        ArgumentNullException.ThrowIfNull(appBuilder);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(getName);

        return appBuilder.AfterSetup(builder => {
            var app = builder.Instance!;
            void Refresh() {
                app.Name = getName(source) ?? throw new InvalidOperationException("应用名称不能为 null。");
            }

            Refresh();
            if (source is not INotifyPropertyChanged observable) return;
            void OnChanged(object? sender, PropertyChangedEventArgs args) {
                if (Dispatcher.UIThread.CheckAccess()) Refresh();
                else Dispatcher.UIThread.Post(Refresh);
            }

            observable.PropertyChanged += OnChanged;
            if (app.ApplicationLifetime is IControlledApplicationLifetime lifetime)
                lifetime.Exit += (_, _) => observable.PropertyChanged -= OnChanged;
        });
    }
}