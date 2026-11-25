namespace Scaffold.Foundation.Views.Models;

public sealed class MainLayoutPreference : CommunityToolkit.Mvvm.ComponentModel.ObservableObject {
    public static MainLayoutPreference Current { get; } = new();
    public MainLayoutMode Mode { get; private set; } = MainLayoutMode.AsideContent;
    public bool IsAside => Mode == MainLayoutMode.AsideContent;
    public int NavigationRow => Mode == MainLayoutMode.BottomContent ? 4 : 1;
    public bool TabsInTitleBar => Mode == MainLayoutMode.BottomContent;
    public bool TabsAtBottom => Mode == MainLayoutMode.HeaderContent;
    public int TabRow => TabsAtBottom ? 4 : TabsInTitleBar ? 0 : 2;
    public int TabColumnSpan => TabsInTitleBar ? 1 : 2;
    public int SelectedIndex {
        get => (int)Mode;
        set {
            if (!SetMode((MainLayoutMode)value)) return;
            AppearancePreferences.Save();
        }
    }

    internal bool SetMode(MainLayoutMode mode) {
        if (!Enum.IsDefined(mode) || Mode == mode) return false;
        Mode = mode;
        OnPropertyChanged(nameof(Mode));
        OnPropertyChanged(nameof(IsAside));
        OnPropertyChanged(nameof(NavigationRow));
        OnPropertyChanged(nameof(TabsInTitleBar));
        OnPropertyChanged(nameof(TabsAtBottom));
        OnPropertyChanged(nameof(TabRow));
        OnPropertyChanged(nameof(TabColumnSpan));
        OnPropertyChanged(nameof(SelectedIndex));
        return true;
    }
}

public enum MainLayoutMode {
    /// <summary>
    /// 左侧菜单栏 左右布局
    /// </summary>
    AsideContent,
    /// <summary>
    /// 上下布局 上导航
    /// </summary>
    HeaderContent,
    /// <summary>
    /// 上下布局 下导航
    /// </summary>
    BottomContent,
}