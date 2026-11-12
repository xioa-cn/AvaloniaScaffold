namespace Scaffold.Mvvm.Region;

public interface IRegionNavigationJournal {
    bool CanGoBack { get; }
    bool CanGoForward { get; }
    Scaffold.Mvvm.Navigation.NavigationContext? CurrentEntry { get; }

    /// <summary>导航到上一条成功的记录；取消或失败时不移动当前位置。</summary>
    void GoBack(Action<Scaffold.Mvvm.Navigation.NavigationResult> navigationCallback);

    /// <summary>导航到下一条成功的记录；取消或失败时不移动当前位置。</summary>
    void GoForward(Action<Scaffold.Mvvm.Navigation.NavigationResult> navigationCallback);

    /// <summary>清空导航历史。</summary>
    void Clear();
}