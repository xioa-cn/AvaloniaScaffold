using System.Data;
using System.Globalization;
using SqlSugar;

namespace Scaffold.Authorization.AuthorizationMapper.Repositories;

public interface IButtonPermissionRepository {
    Task SaveBatchAsync(IReadOnlyList<ButtonPermissionChange> changes);
    Task<int[]?> GetAllowedLevelsAsync(string route, string control);
    Task<IReadOnlySet<string>> GetDeniedAsync(string route, int? level);
    Task SetAllowedLevelsAsync(string route, string control, IReadOnlyCollection<int>? levels);
}

public sealed record ButtonPermissionChange(string Route, string Control, IReadOnlyCollection<int>? Levels);

public sealed class ButtonPermissionRepository(AuthorizationDbContext context) : IButtonPermissionRepository {
    internal static event Action<string>? Changed;

    internal const string CreateTable = """
        CREATE TABLE IF NOT EXISTS AuthorizationButtonPermission (
            Route TEXT NOT NULL, ControlName TEXT NOT NULL, AllowedLevels TEXT NOT NULL,
            PRIMARY KEY (Route, ControlName))
        """;

    public async Task<IReadOnlySet<string>> GetDeniedAsync(string route, int? level) {
        ArgumentException.ThrowIfNullOrWhiteSpace(route);
        var ado = context.Database.Ado;
        await ado.ExecuteCommandAsync(CreateTable);
        var rows = await ado.GetDataTableAsync("""
            SELECT ControlName FROM AuthorizationButtonPermission
            WHERE Route = @route AND NOT EXISTS
              (SELECT 1 FROM json_each(AllowedLevels) WHERE value = @level)
            """, new SugarParameter("@route", route), new SugarParameter("@level", (object?)level ?? DBNull.Value));
        return rows.Rows.Cast<DataRow>().Select(row => (string)row[0]).ToHashSet(StringComparer.Ordinal);
    }

    public async Task<int[]?> GetAllowedLevelsAsync(string route, string control) {
        var ado = context.Database.Ado;
        await ado.ExecuteCommandAsync(CreateTable);
        var rows = await ado.GetDataTableAsync("SELECT AllowedLevels FROM AuthorizationButtonPermission WHERE Route=@route AND ControlName=@control",
            new SugarParameter("@route", route), new SugarParameter("@control", control));
        if (rows.Rows.Count == 0) return null;
        using var json = System.Text.Json.JsonDocument.Parse((string)rows.Rows[0][0]);
        return json.RootElement.EnumerateArray().Select(value => value.GetInt32()).ToArray();
    }

    public Task SetAllowedLevelsAsync(string route, string control, IReadOnlyCollection<int>? levels) =>
        SaveBatchAsync([new(route, control, levels)]);

    public async Task SaveBatchAsync(IReadOnlyList<ButtonPermissionChange> changes) {
        if (changes.Count == 0) return;
        foreach (var change in changes) {
            ArgumentException.ThrowIfNullOrWhiteSpace(change.Route);
            ArgumentException.ThrowIfNullOrWhiteSpace(change.Control);
        }
        var ado = context.Database.Ado;
        await ado.ExecuteCommandAsync(CreateTable);
        await ado.BeginTranAsync();
        try {
            foreach (var change in changes) await WriteAsync(change);
            await ado.CommitTranAsync();
        } catch {
            await ado.RollbackTranAsync();
            throw;
        }
        foreach (var route in changes.Select(change => change.Route).Distinct(StringComparer.Ordinal)) Changed?.Invoke(route);
    }

    private async Task WriteAsync(ButtonPermissionChange change) {
        var (route, control, levels) = change;
        var ado = context.Database.Ado;
        var routeKey = new SugarParameter("@route", route);
        var controlKey = new SugarParameter("@control", control);
        if (levels == null) {
            await ado.ExecuteCommandAsync("DELETE FROM AuthorizationButtonPermission WHERE Route=@route AND ControlName=@control", routeKey, controlKey);
        } else {
            var json = "[" + string.Join(",", levels.Distinct().Order().Select(level => level.ToString(CultureInfo.InvariantCulture))) + "]";
            await ado.ExecuteCommandAsync("""
                INSERT INTO AuthorizationButtonPermission (Route, ControlName, AllowedLevels) VALUES (@route, @control, @levels)
                ON CONFLICT(Route, ControlName) DO UPDATE SET AllowedLevels=excluded.AllowedLevels
                """, routeKey, controlKey, new SugarParameter("@levels", json));
        }
    }
}
