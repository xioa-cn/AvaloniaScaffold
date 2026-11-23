using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Mvvm.Mvvm;

namespace Scaffold.Foundation.Views.ViewModels;

[Component]
public partial class BtnAuthDemoViewModel : ViewModelBase {
    [ScaffoldConstructor(ServiceKeyed = nameof(BtnAuthDemoViewModel), ServiceLifetime = ServiceLifetime.Transient)]
    public BtnAuthDemoViewModel() { }

    [ObservableProperty] public partial int Count { get; set; }
    [RelayCommand] private void Increment() => Count++;
    [RelayCommand] private void Reset() => Count = 0;
}
