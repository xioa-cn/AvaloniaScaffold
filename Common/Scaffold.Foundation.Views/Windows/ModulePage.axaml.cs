using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using AvaloniaEdit.Highlighting;
using Scaffold.Authorization.Utils;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Foundation.Views.ViewModels;
using Scaffold.Mvvm.Navigation;

namespace Scaffold.Foundation.Views.Windows;

[Component]
[ScaffoldView<ModulePageViewModel>(nameof(ModulePageViewModel))]
[PageRouter<Control, ModulePage>(Target = nameof(ModulePage), ContainerName = ScaffoldFoundationViewsCfg.Module,
    ServiceKey = nameof(ModulePage))]
public partial class ModulePage : UserControl {
    [ScaffoldConstructor(ServiceKeyed = nameof(ModulePage), ServiceLifetime = ServiceLifetime.Transient
        , ServiceType = typeof(Control))]
    public ModulePage() {
        InitializeComponent();
        IsVisible = false;
        Editor.SyntaxHighlighting = HighlightingManager.Instance.GetDefinition("XML");
        AttachedToVisualTree += (_, _) => { Online.Shared.UserChanged += SyncAccess; SyncAccess(); };
        DetachedFromVisualTree += (_, _) => {
            Online.Shared.UserChanged -= SyncAccess;
            (DataContext as ModulePageViewModel)?.Clear();
            IsVisible = false;
        };
    }

    private void SyncAccess() {
        if (!Dispatcher.UIThread.CheckAccess()) { Dispatcher.UIThread.Post(SyncAccess); return; }
        IsVisible = Online.Shared.IsSuperuser;
        if (DataContext is not ModulePageViewModel vm) return;
        if (IsVisible) vm.ReloadCommand.Execute(null); else vm.Clear();
    }
}