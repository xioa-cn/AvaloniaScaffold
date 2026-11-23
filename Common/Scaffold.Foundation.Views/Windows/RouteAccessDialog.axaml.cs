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
    public string DialogTitle { get; }
    public MenuGrade[] Grades { get; }
    public bool Restricted { get; private set; }
    public string Summary => !Restricted ? LangSource.Instance.RouteEditor_AllSummary : Grades.Count(grade => grade.Selected) switch {
        0 => LangSource.Instance.RouteEditor_EmptySummary,
        var count => string.Format(LangSource.Instance.RouteEditor_SelectionSummary, count)
    };
    internal bool Accepted { get; set; }

    public RouteAccessSelection(NavigationDraft page) : this(LangSource.Instance.RouteEditor_DialogTitle, page.Title, page.Restricted, page.Grades) { }

    public RouteAccessSelection(string dialogTitle, string title, bool restricted, IEnumerable<MenuGrade> grades) {
        DialogTitle = dialogTitle;
        Title = title;
        Restricted = restricted;
        Grades = grades.Select(grade => grade.Copy()).ToArray();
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
