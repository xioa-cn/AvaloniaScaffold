using System.Globalization;
using Scaffold.Authorization.Utils;

namespace Scaffold.Foundation.Views.ViewModels;

internal static class UserAvatar {
    public static string Name(OnlineUser? user) => string.IsNullOrWhiteSpace(user?.Name) ? user?.Account.Trim() ?? "" : user.Name.Trim();

    public static string Initial(OnlineUser? user) {
        var name = Name(user);
        return name.Length == 0 ? "—" : StringInfo.GetNextTextElement(name).ToUpperInvariant();
    }
}
