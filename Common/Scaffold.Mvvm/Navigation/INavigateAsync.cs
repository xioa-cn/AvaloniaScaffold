namespace Scaffold.Mvvm.Navigation;

public interface INavigateAsync {
    void RequestNavigate(Uri target, Action<NavigationResult> navigationCallback, NavigationParameters? navigationParameters = null);
}