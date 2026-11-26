using Avalonia.Controls;

namespace Scaffold.Mvvm.Navigation;

public interface INavigationPageBinding {
    void BindPage(Control page);
}

public interface IPageViewModel<out T> where T : Control {
    T? BindingPage { get; }

    void Initialize() {
        this.BindingPage?.DataContext = this;
    }
}