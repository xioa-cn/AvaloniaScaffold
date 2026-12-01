using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Interactivity;
using Avalonia.Layout;

namespace Scaffold.Resources.Controls;

public partial class PageFooter : UserControl {
    public static readonly StyledProperty<IReadOnlyList<int>?> PageSizeOptionsProperty = AvaloniaProperty.Register<PageFooter, IReadOnlyList<int>?>(nameof(PageSizeOptions));
    public static readonly StyledProperty<int> PageSizeProperty = AvaloniaProperty.Register<PageFooter, int>(nameof(PageSize), 10, validate: size => size > 0, defaultBindingMode: BindingMode.TwoWay);
    public static readonly StyledProperty<bool> ShowPageSizeSelectorProperty = AvaloniaProperty.Register<PageFooter, bool>(nameof(ShowPageSizeSelector), true);
    public static readonly StyledProperty<string> PageSizeTextProperty = AvaloniaProperty.Register<PageFooter, string>(nameof(PageSizeText), "");
    public IReadOnlyList<int>? PageSizeOptions { get => GetValue(PageSizeOptionsProperty); set => SetValue(PageSizeOptionsProperty, value); }
    public int PageSize { get => GetValue(PageSizeProperty); set => SetValue(PageSizeProperty, value); }
    public bool ShowPageSizeSelector { get => GetValue(ShowPageSizeSelectorProperty); set => SetValue(ShowPageSizeSelectorProperty, value); }
    public string PageSizeText { get => GetValue(PageSizeTextProperty); set => SetValue(PageSizeTextProperty, value); }
    public static readonly StyledProperty<int> CurrentPageProperty = AvaloniaProperty.Register<PageFooter, int>(nameof(CurrentPage), 1, defaultBindingMode: BindingMode.TwoWay);
    public static readonly StyledProperty<int> PageCountProperty = AvaloniaProperty.Register<PageFooter, int>(nameof(PageCount), 1);
    public static readonly StyledProperty<string> SummaryFormatProperty = AvaloniaProperty.Register<PageFooter, string>(nameof(SummaryFormat), "");
    public static readonly StyledProperty<string> PreviousTextProperty = AvaloniaProperty.Register<PageFooter, string>(nameof(PreviousText), "");
    public static readonly StyledProperty<string> NextTextProperty = AvaloniaProperty.Register<PageFooter, string>(nameof(NextText), "");
    public static readonly StyledProperty<string> GapTextProperty = AvaloniaProperty.Register<PageFooter, string>(nameof(GapText), "");

    public int CurrentPage { get => GetValue(CurrentPageProperty); set => SetValue(CurrentPageProperty, value); }
    public int PageCount { get => GetValue(PageCountProperty); set => SetValue(PageCountProperty, value); }
    public string SummaryFormat { get => GetValue(SummaryFormatProperty); set => SetValue(SummaryFormatProperty, value); }
    public string PreviousText { get => GetValue(PreviousTextProperty); set => SetValue(PreviousTextProperty, value); }
    public string NextText { get => GetValue(NextTextProperty); set => SetValue(NextTextProperty, value); }
    public string GapText { get => GetValue(GapTextProperty); set => SetValue(GapTextProperty, value); }

    public PageFooter() {
        InitializeComponent();
        UpdateSizeOptions();
        RenderPages();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) {
        base.OnPropertyChanged(change);
        if (change.Property == PageSizeOptionsProperty || change.Property == ShowPageSizeSelectorProperty) UpdateSizeOptions();
        if (change.Property == PageSizeProperty && SizePicker is not null) SizePicker.SelectedItem = PageSize;
        if (change.Property == PageSizeTextProperty && SizeLabel is not null) {
            SizeLabel.Text = PageSizeText;
            Avalonia.Automation.AutomationProperties.SetName(SizePicker, PageSizeText);
        }
        if (change.Property == CurrentPageProperty || change.Property == PageCountProperty || change.Property == SummaryFormatProperty ||
            change.Property == PreviousTextProperty || change.Property == NextTextProperty || change.Property == GapTextProperty) RenderPages();
    }

    private void UpdateSizeOptions() {
        if (SizePicker is null) return;
        var options = PageSizeOptions?.Where(size => size > 0).Distinct().ToArray() ?? [];
        SizePicker.ItemsSource = options;
        SizePicker.SelectedItem = PageSize;
        SizeGroup.IsVisible = ShowPageSizeSelector && options.Length > 0;
    }

    private void OnSizeSelected(object? sender, SelectionChangedEventArgs args) {
        if (SizePicker?.SelectedItem is int size && size != PageSize) SetCurrentValue(PageSizeProperty, size);
    }

    private int DisplayPage => PageCount <= 0 ? 0 : Math.Clamp(CurrentPage, 1, PageCount);

    private void OnPrevious(object? sender, RoutedEventArgs args) {
        var page = DisplayPage;
        if (page > 1) SetCurrentValue(CurrentPageProperty, page - 1);
    }

    private void OnNext(object? sender, RoutedEventArgs args) {
        var page = DisplayPage;
        if (page < PageCount) SetCurrentValue(CurrentPageProperty, page + 1);
    }

    private void RenderPages() {
        if (Numbers is null) return;
        var count = Math.Max(0, PageCount);
        var current = DisplayPage;
        Summary.Text = string.Format(SummaryFormat, current, count);
        Previous.Content = PreviousText;
        Next.Content = NextText;
        Previous.IsEnabled = current > 1;
        Next.IsEnabled = current < count;
        Numbers.Children.Clear();
        if (count == 0) return;
        var pages = new SortedSet<int> { 1, count, current };
        if (current > 1) pages.Add(current - 1);
        if (current < count) pages.Add(current + 1);
        var last = 0;
        foreach (var page in pages) {
            if (page - last == 2) AddNumber(page - 1, current);
            else if (page - last > 2) Numbers.Children.Add(new TextBlock { Text = GapText, Margin = new Thickness(5, 0), VerticalAlignment = VerticalAlignment.Center });
            AddNumber(page, current);
            last = page;
        }
    }

    private void AddNumber(int page, int current) {
        var button = new Button { Content = page, Margin = new Thickness(2), MinWidth = 32, HorizontalContentAlignment = HorizontalAlignment.Center };
        button.Classes.Set("current", page == current);
        button.Click += (_, _) => SetCurrentValue(CurrentPageProperty, page);
        Numbers.Children.Add(button);
    }
}