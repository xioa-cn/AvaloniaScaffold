using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Scaffold.Configuration.Settings;
using Scaffold.Mvvm.Desktops;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Foundation.Views.ViewModels;

namespace Scaffold.Foundation.Views.Windows;

[Component]
public sealed class LoginWorkspaceHost {
    private readonly Control _workspace;
    private readonly MainPageViewModel _workspaceModel;
    private readonly IDesktopToplevel _desktop;
    private readonly IOptions<StartupSetting> _settings;
    private WindowDecorations? _workspaceDecorations;

    [ScaffoldConstructor(ServiceLifetime = ServiceLifetime.Transient)]
    public LoginWorkspaceHost([FromKeyedServices(nameof(MainPage))] Control workspace,
        [FromKeyedServices(nameof(MainPageViewModel))]
        MainPageViewModel workspaceModel, IDesktopToplevel desktop, IOptions<StartupSetting> settings) =>
        (_workspace, _workspaceModel, _desktop, _settings) = (workspace, workspaceModel, desktop, settings);

    public void ConfigureLoginWindow() {
        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime) return;
        if (_desktop.GetCurrentState() is WindowState.Maximized or WindowState.FullScreen)
            _desktop.SetWindowState(WindowState.Normal);
        _workspaceDecorations ??= _desktop.SetDecorations(WindowDecorations.None);
        _desktop.ChangeSize(new Size(800, 480));
        _desktop.SetDraggable(true);
    }

    public void CloseLoginWindow() {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime) _desktop.Close();
    }

    public void OpenWorkspace() {
        _workspace.DataContext = _workspaceModel;
        switch (Application.Current?.ApplicationLifetime) {
            case IClassicDesktopStyleApplicationLifetime:
                if (_workspaceDecorations is { } decorations) _desktop.SetDecorations(decorations);
                _desktop.SetContent(_workspace);
                _desktop.SetDraggable(false);
                _desktop.ChangeSize(new Size(_settings.Value.WindowWidth, _settings.Value.WindowHeight));
                break;
            case ISingleViewApplicationLifetime single:
                single.MainView = _workspace;
                break;
            default: throw new InvalidOperationException("No workspace host.");
        }
    }
}