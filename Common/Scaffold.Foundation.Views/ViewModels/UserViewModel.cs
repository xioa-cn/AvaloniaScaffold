using Microsoft.Extensions.DependencyInjection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Scaffold.Authorization.AuthorizationMapper.Mapper;
using Scaffold.Authorization.AuthorizationMapper.Services;
using Scaffold.Mvvm.Navigation;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Mvvm.Mvvm;

namespace Scaffold.Foundation.Views.ViewModels;

[Component]
public partial class UserViewModel : ViewModelBase, INavigationAware {
    private readonly AuthorizationUserService _users;
    private readonly IAuthorizationGradeService _grades;
    private List<UserSummary> _all = [];
    public int UserCount => _all.Count;
    private int? _target;

    [ScaffoldConstructor(ServiceKeyed = nameof(UserViewModel), ServiceLifetime = ServiceLifetime.Transient)]
    public UserViewModel(AuthorizationUserService users, IAuthorizationGradeService grades) =>
        (_users, _grades) = (users, grades);

    [ObservableProperty] public partial bool Busy { get; set; }
    [ObservableProperty] public partial string? Error { get; set; }
    [ObservableProperty] public partial string Search { get; set; } = "";
    [ObservableProperty] public partial IReadOnlyList<UserSummary> Rows { get; set; } = [];
    [ObservableProperty] public partial IReadOnlyList<AuthorizationGrade> Grades { get; set; } = [];
    private UserSummary[] _matches = [];
    public IReadOnlyList<int> PageSizeOptions { get; } = [5, 10, 20, 50, 100];
    [ObservableProperty] public partial int PageSize { get; set; } = 10;
    [ObservableProperty] public partial int PageCount { get; set; }
    [ObservableProperty] public partial int CurrentPage { get; set; } = 1;
    [ObservableProperty] public partial AuthorizationGrade? Grade { get; set; }
    [ObservableProperty] public partial string Account { get; set; } = "";
    [ObservableProperty] public partial string DisplayName { get; set; } = "";
    [ObservableProperty] public partial string Password { get; set; } = "";

    [ObservableProperty, NotifyPropertyChangedFor(nameof(Browsing))]
    public partial bool Editing { get; set; }

    [ObservableProperty, NotifyPropertyChangedFor(nameof(Browsing))]
    public partial bool Deleting { get; set; }

    public bool Browsing => !Editing && !Deleting;
    public bool Empty => Rows.Count == 0;
    partial void OnRowsChanged(IReadOnlyList<UserSummary> value) => OnPropertyChanged(nameof(Empty));
    partial void OnSearchChanged(string value) => Filter(true);
    partial void OnPageSizeChanged(int value) => UpdatePagination(true);
    partial void OnCurrentPageChanged(int value) => ShowPage();
    private bool _lowestPrivilegeFirst;
    public string GradeSortArrow => _lowestPrivilegeFirst ? "↓" : "↑";

    [RelayCommand]
    private void ToggleGradeSort() {
        _lowestPrivilegeFirst = !_lowestPrivilegeFirst;
        OnPropertyChanged(nameof(GradeSortArrow));
        Filter(true);
    }

    private void Filter(bool reset = false) {
        var term = Search.Trim();
        var matches = _all.Where(row => row.Account.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                                        row.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                                        row.GradeLabel.Contains(term, StringComparison.OrdinalIgnoreCase));
        _matches = (_lowestPrivilegeFirst
            ? matches.OrderByDescending(row => row.Level)
            : matches.OrderBy(row => row.Level)).ToArray();
        UpdatePagination(reset);
    }

    private void UpdatePagination(bool reset) {
        PageCount = (int)Math.Ceiling(_matches.Length / (double)PageSize);
        var page = reset ? 1 : Math.Clamp(CurrentPage, 1, Math.Max(1, PageCount));
        if (CurrentPage != page) CurrentPage = page;
        else ShowPage();
    }

    private void ShowPage() => Rows = _matches.Skip((CurrentPage - 1) * PageSize).Take(PageSize).ToArray();

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedTo(NavigationContext context) => RefreshCommand.Execute(null);
    public void OnNavigatedFrom(NavigationContext context) => Cancel();

    private async Task RunAsync(Func<Task> action) {
        if (Busy) return;
        Busy = true;
        Error = null;
        try {
            await action();
        }
        catch (Exception) {
            Error = LangSource.Instance.UserPage_OperationError;
        }
        finally {
            Busy = false;
        }
    }

    private async Task ReloadAsync() {
        Grades = await _grades.ListGradesAsync();
        _all = await _users.ListAsync();
        OnPropertyChanged(nameof(UserCount));
        Filter();
    }

    [RelayCommand]
    private Task RefreshAsync() => RunAsync(ReloadAsync);

    [RelayCommand]
    private void Create() => Open(null);

    [RelayCommand]
    private void Edit(UserSummary row) => Open(row);

    private void Open(UserSummary? user) {
        Error = Grades.Count == 0 ? LangSource.Instance.UserPage_NoGrades : null;
        _target = user?.Id;
        Creating = user == null;
        Account = user?.Account ?? "";
        DisplayName = user?.Name ?? "";
        Password = "";
        Grade = Grades.FirstOrDefault(grade => grade.Level == user?.Level);
        Editing = true;
    }

    [ObservableProperty] public partial bool Creating { get; set; }

    [RelayCommand]
    private void RequestDelete(UserSummary row) {
        Error = null;
        _target = row.Id;
        Account = row.Account;
        Deleting = true;
    }

    [RelayCommand]
    private void Cancel() {
        Password = "";
        Editing = Deleting = false;
        _target = null;
        Error = null;
    }

    [RelayCommand]
    private Task SaveAsync() => RunAsync(async () => {
        if (!Editing) return;
        if (string.IsNullOrWhiteSpace(Account) || string.IsNullOrWhiteSpace(DisplayName) || Grade == null ||
            ((_target == null || Password.Length > 0) && string.IsNullOrWhiteSpace(Password))) {
            Error = LangSource.Instance.UserPage_Invalid;
            return;
        }

        if (_all.Any(user => user.Id != _target && user.Account == Account.Trim())) {
            Error = LangSource.Instance.UserPage_Duplicate;
            return;
        }

        if (!await _users.SaveAsync(_target, Account, DisplayName, Grade.Level, Password)) {
            Error = LangSource.Instance.UserPage_Stale;
            return;
        }

        Cancel();
        await ReloadAsync();
    });

    [RelayCommand]
    private Task DeleteAsync() => RunAsync(async () => {
        if (!Deleting || _target is not int id) return;
        var removed = await _users.DeleteAsync(id);
        Cancel();
        await ReloadAsync();
        if (!removed) Error = LangSource.Instance.UserPage_Stale;
    });
}