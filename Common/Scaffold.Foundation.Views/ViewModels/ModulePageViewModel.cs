using System.Text;
using System.Xml;
using AvaloniaEdit.Document;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.Authorization.Utils;
using Scaffold.DependencyInjection.Attributes;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Mvvm.Module;
using Scaffold.Mvvm.Mvvm;

namespace Scaffold.Foundation.Views.ViewModels;

[Component]
public partial class ModulePageViewModel : ViewModelBase, IAutomaticGeneration {
    [Inject, FromContainer] private readonly UsingModuleKeys _modules;
    private string? _original;
    public string FilePath => _modules.ConfigurationPath;
    public TextDocument Document { get; } = new();
    [ObservableProperty] public partial string Status { get; set; } = "";

    [InjectionConstructor]
    [ScaffoldConstructor(ServiceKeyed = nameof(ModulePageViewModel), ServiceLifetime = ServiceLifetime.Transient)]
    public partial ModulePageViewModel();

    public void ConstructionInitialization() {
        Document.TextChanged += (_, _) => {
            Status = Dirty ? LangSource.Instance.ModuleEditor_Dirty : "";
            SaveCommand.NotifyCanExecuteChanged();
        };
    }

    private bool Dirty => _original != null && _original != Document.Text;
    private bool CanSave => Online.Shared.IsSuperuser && Dirty;

    internal void Clear() {
        _original = null;
        Document.Text = "";
        Document.UndoStack.ClearAll();
        Status = "";
        SaveCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void Reload() {
        if (!Online.Shared.IsSuperuser) { Clear(); return; }
        try {
            _original = File.ReadAllText(FilePath);
            Document.Text = _original;
            Document.UndoStack.ClearAll();
            Status = "";
            SaveCommand.NotifyCanExecuteChanged();
        } catch (Exception error) when (error is IOException or UnauthorizedAccessException) { Status = error.Message; }
    }

    [RelayCommand(CanExecute = nameof(CanSave))]
    private void Save() {
        if (!CanSave) return;
        try {
            var text = Document.Text;
            var bytes = Encoding.UTF8.GetBytes(text);
            using var stream = new MemoryStream(bytes);
            UsingModuleKeysExtensions.ParseConfiguration(stream);
            if (File.ReadAllText(FilePath) != _original) { Status = LangSource.Instance.ModuleEditor_Conflict; return; }
            var temp = $"{FilePath}.{Guid.NewGuid():N}.tmp";
            try {
                File.WriteAllBytes(temp, bytes);
                if (!Online.Shared.IsSuperuser) { Clear(); return; }
                File.Replace(temp, FilePath, null);
            } finally { if (File.Exists(temp)) File.Delete(temp); }
            _original = text;
            Status = LangSource.Instance.ModuleEditor_Saved;
            SaveCommand.NotifyCanExecuteChanged();
        } catch (Exception error) when (error is XmlException or IOException or UnauthorizedAccessException) { Status = error.Message; }
    }
}