using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Scaffold.Foundation.Views.Models;
using Ursa.Controls.OverlayShared;

namespace Scaffold.Foundation.Views.Windows;

public sealed partial class RouteAccessSelection : ObservableObject {
    public string Title { get; }
    public MenuGrade[] Grades { get; }
    public bool Restricted { get; private set; }
    public string Summary => !Restricted ? "当前不限等级，新增等级也可查看。" : Grades.Count(grade => grade.Selected) switch {
        0 => "未选择等级，无人可从此入口查看。",
        var count => $"仅允许选中的 {count} 个等级查看。"
    };
    internal bool Accepted { get; set; }

    public RouteAccessSelection(NavigationDraft page) {
        Title = page.Title;
        Restricted = page.Restricted;
        Grades = page.Grades.Select(grade => grade.Copy()).ToArray();
        foreach (var grade in Grades) {
            if (!Restricted) grade.Selected = false;
            grade.PropertyChanged += (_, _) => {
                Restricted = true;
                OnPropertyChanged(nameof(Summary));
            };
        }
    }

    [RelayCommand] private void AllowAll() {
        foreach (var grade in Grades) grade.Selected = false;
        Restricted = false;
        OnPropertyChanged(nameof(Summary));
    }
}

public partial class RouteAccessDialog : UserControl {
    public RouteAccessDialog() => InitializeComponent();

    private void OnCancel(object? sender, RoutedEventArgs args) =>
        this.FindAncestorOfType<OverlayFeedbackElement>()?.Close();

    private void OnApply(object? sender, RoutedEventArgs args) {
        if (DataContext is RouteAccessSelection editor) editor.Accepted = true;
        this.FindAncestorOfType<OverlayFeedbackElement>()?.Close();
    }
}