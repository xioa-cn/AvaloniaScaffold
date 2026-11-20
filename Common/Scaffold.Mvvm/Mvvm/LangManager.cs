using System.Globalization;
using Avalonia;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Messaging;

namespace Scaffold.Mvvm.Mvvm;

public interface ILanguageSource {
    void ApplyLanguage(string langKey);
}

public class LangManager {
    private sealed record LanguageChanged(string Key);
    private static readonly WeakReferenceMessenger Changes = new();
    private static volatile string currentLanguage = Normalize(CultureInfo.CurrentUICulture.Name);

    public static LangManager Instance { get; } = new();
    public string CurrentLanguage => currentLanguage;

    public void Register(ILanguageSource source) {
        Changes.Register<ILanguageSource, LanguageChanged>(source, static (recipient, message) => recipient.ApplyLanguage(message.Key));
        source.ApplyLanguage(currentLanguage);
    }

    public async Task ChangeLangAsync(string langKey) {
        ArgumentException.ThrowIfNullOrWhiteSpace(langKey);
        if (Application.Current is not null && !Dispatcher.UIThread.CheckAccess())
            await Dispatcher.UIThread.InvokeAsync(() => Apply(langKey));
        else Apply(langKey);
    }

    public void ChangeLang(string langKey) {
        ArgumentException.ThrowIfNullOrWhiteSpace(langKey);
        if (Application.Current is not null && !Dispatcher.UIThread.CheckAccess())
            Dispatcher.UIThread.Invoke(() => Apply(langKey));
        else Apply(langKey);
    }

    private static void Apply(string langKey) {
        var key = Normalize(langKey);
        if (currentLanguage == key) return;
        currentLanguage = key;
        Changes.Send(new LanguageChanged(key));
    }

    private static string Normalize(string key) => key.Trim().Replace('-', '_').ToLowerInvariant();
}