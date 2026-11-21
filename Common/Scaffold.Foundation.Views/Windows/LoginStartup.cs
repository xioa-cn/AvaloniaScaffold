using Microsoft.Extensions.DependencyInjection;
using Scaffold.Authorization.AuthorizationMapper.Services;
using Scaffold.Authorization.Utils;
using Scaffold.Configuration.Settings;
using Scaffold.DependencyInjection.Extensions;
using Scaffold.Foundation.Views.ViewModels;

namespace Scaffold.Foundation.Views.Windows;

public static class LoginStartup {
    public static string SelectView(StartupSetting settings) {
        if (settings.Module != ScaffoldFoundationViewsCfg.Module || settings.ViewKeyed != nameof(LoginPage))
            return settings.ViewKeyed;
        try {
            if (RememberedLogin.Read() is not { Automatic: true } saved) return nameof(LoginPage);
            using var scope = ScaffoldDiCollection.ServiceProvider(settings.Module)!.CreateScope();
            var users = scope.ServiceProvider.GetRequiredService<AuthorizationUserService>();
            if (users.SignInAsync(saved.Account, saved.Password).GetAwaiter().GetResult()) return nameof(MainPage);
            (saved with { Automatic = false }).Save();
        } catch (Exception) {
            Online.Shared.SignOut();
        }
        return nameof(LoginPage);
    }
}
