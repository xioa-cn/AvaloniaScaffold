using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Mvvm.Mvvm;
using Scaffold.Mvvm.Navigation;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Scaffold.Authorization.AuthorizationMapper.Mapper;
using Scaffold.Authorization.AuthorizationMapper.Services;

namespace Scaffold.Foundation.Views.ViewModels;

[Component]
public partial class AuthViewModel : ViewModelBase, INavigationAware {
    private readonly IAuthorizationGradeService _grades;
    private List<AuthorizationGrade> _all = [];
    public IReadOnlyList<AuthorizationGrade> Grades => _all;
    public IReadOnlyList<int> PageSizeOptions { get; } = [5, 10, 20, 50, 100];
    [ObservableProperty] public partial int PageSize { get; set; } = 10;
    private AuthorizationGrade[] _matches = [];
    [ObservableProperty] public partial int CurrentPage { get; set; } = 1;
    [ObservableProperty] public partial int PageCount { get; set; }
    private AuthorizationGrade? _target;
    [ObservableProperty] public partial string Search { get; set; } = "";
    [ObservableProperty] public partial IReadOnlyList<AuthorizationGrade> Rows { get; set; } = [];

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasLevelError)),
     NotifyPropertyChangedFor(nameof(IsLevelValid)), NotifyPropertyChangedFor(nameof(ShowFormError))]
    public partial string Level { get; set; } = "";

    public bool IsLevelValid => int.TryParse(Level, out _);
    public bool HasLevelError => !string.IsNullOrEmpty(Level) && !IsLevelValid;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowFormError))]
    public partial string GradeName { get; set; } = "";

    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowFormError))]
    public partial string? Description { get; set; }

    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowFormError))]
    public partial bool SaveAttempted { get; set; }

    private bool IsFormValid => IsLevelValid && !string.IsNullOrWhiteSpace(GradeName) &&
                                GradeName.Trim().Length <= 64 && Description is not { Length: > 512 };

    public bool ShowFormError => SaveAttempted && !IsFormValid;
    [ObservableProperty] public partial string? Error { get; set; }
    [ObservableProperty] public partial bool Busy { get; set; }
    [ObservableProperty] public partial bool Editing { get; set; }
    [ObservableProperty] public partial bool Deleting { get; set; }
    [ObservableProperty] public partial bool Creating { get; set; }
    public bool Empty => Rows.Count == 0;
    partial void OnRowsChanged(IReadOnlyList<AuthorizationGrade> value) => OnPropertyChanged(nameof(Empty));
    partial void OnSearchChanged(string value) => Filter(resetPage: true);
    partial void OnCurrentPageChanged(int value) => ShowPage();
    partial void OnPageSizeChanged(int value) => UpdatePagination(resetPage: true);

    [ScaffoldConstructor(ServiceKeyed = nameof(AuthViewModel), ServiceLifetime = ServiceLifetime.Transient)]
    public AuthViewModel(IAuthorizationGradeService grades) => _grades = grades;

    public bool IsNavigationTarget(NavigationContext navigationContext) => true;
    public void OnNavigatedTo(NavigationContext navigationContext) => RefreshCommand.Execute(null);
    public void OnNavigatedFrom(NavigationContext navigationContext) { }

    private bool _lowestPrivilegeFirst;
    public string GradeSortArrow => _lowestPrivilegeFirst ? "↓" : "↑";
    [RelayCommand] private void ToggleGradeSort() {
        _lowestPrivilegeFirst = !_lowestPrivilegeFirst;
        OnPropertyChanged(nameof(GradeSortArrow));
        Filter(true);
    }
    private void Filter(bool resetPage = false) {
        var term = Search?.Trim() ?? "";
        var matches = _all.Where(row => row.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                                     row.Level.ToString().Contains(term) ||
                                     row.Description?.Contains(term, StringComparison.OrdinalIgnoreCase) == true);
        _matches = (_lowestPrivilegeFirst ? matches.OrderByDescending(row => row.Level) : matches.OrderBy(row => row.Level)).ToArray();
        UpdatePagination(resetPage);
    }

    private void UpdatePagination(bool resetPage) {
        PageCount = (int)Math.Ceiling(_matches.Length / (double)PageSize);
        var page = resetPage ? 1 : Math.Clamp(CurrentPage, 1, Math.Max(1, PageCount));
        if (CurrentPage != page) CurrentPage = page;
        else ShowPage();
    }

    private void ShowPage() => Rows = _matches.Skip((CurrentPage - 1) * PageSize).Take(PageSize).ToArray();

    private async Task RunAsync(Func<Task> action) {
        if (Busy) return;
        Busy = true;
        Error = null;
        try {
            await action();
        }
        catch (Exception exception) {
            Error = exception.GetBaseException().Message;
        }
        finally {
            Busy = false;
        }
    }

    private async Task ReadAsync() {
        _all = await _grades.ListGradesAsync();
        OnPropertyChanged(nameof(Grades));
        Filter();
    }

    [RelayCommand]
    private Task RefreshAsync() => RunAsync(ReadAsync);

    [RelayCommand]
    private void Create() => Open(null, false);

    [RelayCommand]
    private void Edit(AuthorizationGrade row) => Open(row, false);

    [RelayCommand]
    private void RequestDelete(AuthorizationGrade row) => Open(row, true);

    private void Open(AuthorizationGrade? row, bool delete) {
        SaveAttempted = false;
        _target = row;
        Creating = row == null;
        Level = row?.Level.ToString() ?? "";
        GradeName = row?.Name ?? "";
        Description = row?.Description;
        Error = null;
        Editing = !delete;
        Deleting = delete;
    }

    [RelayCommand]
    private void Cancel() {
        Editing = Deleting = false;
        Error = null;
        _target = null;
    }

    [RelayCommand]
    private Task SaveAsync() => RunAsync(async () => {
        var lang = LangSource.Instance;
        if (!Editing) return;
        SaveAttempted = true;
        if (!IsFormValid || !int.TryParse(Level, out var number)) return;

        var detail = string.IsNullOrWhiteSpace(Description) ? null : Description.Trim();
        if (_target == null) {
            if (_all.Any(row => row.Level == number)) {
                Error = lang.AuthPage_Duplicate;
                return;
            }

            await _grades.CreateGradeAsync(number, GradeName.Trim(), detail);
        }
        else if (!await _grades.UpdateGradeAsync(_target.Id, GradeName.Trim(), detail)) {
            Error = lang.AuthPage_Missing;
            return;
        }

        Cancel();
        await ReadAsync();
    });

    [RelayCommand]
    private Task DeleteAsync() => RunAsync(async () => {
        if (!Deleting || _target == null) return;
        if (!await _grades.DeleteUnusedGradeAsync(_target.Id)) {
            Error = LangSource.Instance.AuthPage_DeleteBlocked;
            return;
        }

        Cancel();
        await ReadAsync();
    });
}