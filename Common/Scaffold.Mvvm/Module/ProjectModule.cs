namespace Scaffold.Mvvm.Module;

public class ProjectModule {
    private IReadOnlyDictionary<string, ScaffoldModule>? _modules;
    private IReadOnlyDictionary<string, ScaffoldModule>? _usingModules;

    public ProjectModule() {
    }

    public void LocatorModule(Dictionary<string, ScaffoldModule> modules) {
        _modules = modules.AsReadOnly();
    }

    public IReadOnlyDictionary<string, ScaffoldModule>? UsingModules =>
        _usingModules;

    private IReadOnlyDictionary<string, ScaffoldModule> LocatorModules =>
        _modules ?? new Dictionary<string, ScaffoldModule>();

    public void SetUsingModules(Func<KeyValuePair<string, ScaffoldModule>, bool> func) {
        var dic = new Dictionary<string, ScaffoldModule>();
        foreach (var module in LocatorModules) {
            var ret = func(module);

            if (ret) {
                dic.Add(module.Key, module.Value);
            }
        }

        _usingModules = dic;
    }
}