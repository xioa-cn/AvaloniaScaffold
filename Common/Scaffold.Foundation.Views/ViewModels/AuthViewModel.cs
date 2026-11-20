using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Mvvm.Mvvm;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Scaffold.Authorization.AuthorizationMapper;
using Scaffold.Authorization.AuthorizationMapper.Mapper;
using Scaffold.Authorization.AuthorizationMapper.Services;

namespace Scaffold.Foundation.Views.ViewModels;

[Component]
public partial class AuthViewModel : ViewModelBase {
    private readonly IServiceScopeFactory _scopes;
    private List<AuthorizationGrade> _all = [];
    public IReadOnlyList<int> PageSizeOptions { get; } = [5, 10, 20, 50, 100];
    [ObservableProperty] private int _pageSize = 10;
    private AuthorizationGrade[] _matches = [];
    [ObservableProperty] private int _currentPage = 1;
    [ObservableProperty] private int _pageCount;
    private AuthorizationGrade? _target;
    private bool _schemaReady;
    [ObservableProperty] private string _search = "";
    [ObservableProperty] private IReadOnlyList<AuthorizationGrade> _rows = [];

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasLevelError)),
     NotifyPropertyChangedFor(nameof(IsLevelValid)), NotifyPropertyChangedFor(nameof(ShowFormError))]
    private string _level = "";

    public bool IsLevelValid => int.TryParse(Level, out _);
    public bool HasLevelError => !string.IsNullOrEmpty(Level) && !IsLevelValid;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowFormError))]
    private string _gradeName = "";

    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowFormError))]
    private string? _description;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowFormError))]
    private bool _saveAttempted;

    private bool IsFormValid => IsLevelValid && !string.IsNullOrWhiteSpace(GradeName) &&
                                GradeName.Trim().Length <= 64 && Description is not { Length: > 512 };

    public bool ShowFormError => SaveAttempted && !IsFormValid;
    [ObservableProperty] private string? _error;
    [ObservableProperty] private bool _busy;
    [ObservableProperty] private bool _editing;
    [ObservableProperty] private bool _deleting;
    [ObservableProperty] private bool _creating;
    public bool Empty => Rows.Count == 0;
    partial void OnRowsChanged(IReadOnlyList<AuthorizationGrade> value) => OnPropertyChanged(nameof(Empty));
    partial void OnSearchChanged(string value) => Filter(resetPage: true);
    partial void OnCurrentPageChanged(int value) => ShowPage();
    partial void OnPageSizeChanged(int value) => UpdatePagination(resetPage: true);

    [ScaffoldConstructor(ServiceKeyed = nameof(AuthViewModel), ServiceLifetime = ServiceLifetime.Transient)]
    public AuthViewModel(IServiceScopeFactory scopes) => _scopes = scopes;

    private void Filter(bool resetPage = false) {
        var term = Search?.Trim() ?? "";
        _matches = _all.Where(row => row.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                                     row.Level.ToString().Contains(term) ||
                                     row.Description?.Contains(term, StringComparison.OrdinalIgnoreCase) == true)
            .ToArray();
        UpdatePagination(resetPage);
    }

    private void UpdatePagination(bool resetPage) {
        PageCount = (int)Math.Ceiling(_matches.Length / (double)PageSize);
        var page = resetPage ? 1 : Math.Clamp(CurrentPage, 1, Math.Max(1, PageCount));
        if (CurrentPage != page) CurrentPage = page;
        else ShowPage();
    }

    private void ShowPage() => Rows = _matches.Skip((CurrentPage - 1) * PageSize).Take(PageSize).ToArray();

    private async Task RunAsync(Func<IAuthorizationPermissionService, Task> action) {
        if (Busy) return;
        Busy = true;
        Error = null;
        try {
            await using var scope = _scopes.CreateAsyncScope();
            if (!_schemaReady) {
                var context = scope.ServiceProvider.GetRequiredService<AuthorizationDbContext>();
                if (!context.Database.DbMaintenance.IsAnyTable(nameof(AuthorizationGrade), false) ||
                    !context.Database.DbMaintenance.IsAnyTable(nameof(AuthorizationUser), false))
                    context.EnsureSqliteSchema();
                _schemaReady = true;
            }

            await action(scope.ServiceProvider.GetRequiredService<IAuthorizationPermissionService>());
        }
        catch (Exception exception) {
            Error = exception.GetBaseException().Message;
        }
        finally {
            Busy = false;
        }
    }

    private async Task ReadAsync(IAuthorizationPermissionService service) {
        _all = await service.ListGradesAsync();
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
    private Task SaveAsync() => RunAsync(async service => {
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

            await service.CreateGradeAsync(number, GradeName.Trim(), detail);
        }
        else if (!await service.UpdateGradeAsync(_target.Id, GradeName.Trim(), detail)) {
            Error = lang.AuthPage_Missing;
            return;
        }

        Cancel();
        await ReadAsync(service);
    });

    [RelayCommand]
    private Task DeleteAsync() => RunAsync(async service => {
        if (!Deleting || _target == null) return;
        if (!await service.DeleteUnusedGradeAsync(_target.Id)) {
            Error = LangSource.Instance.AuthPage_DeleteBlocked;
            return;
        }

        Cancel();
        await ReadAsync(service);
    });
}