using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Scaffold.Foundation.Views.ViewModels;

internal sealed record RememberedLogin(string Account, string Password, bool Automatic) {
    public override string ToString() => nameof(RememberedLogin);

    // 按 Windows 用户和安装目录隔离。旧 login.bin 不自动导出，需用户重新勾选记住密码。
    private static string FileName {
        get {
            var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!Path.IsPathFullyQualified(root)) throw new IOException("找不到当前用户的应用数据目录。");
            var install = SHA256.HashData(Encoding.UTF8.GetBytes(AppContext.BaseDirectory));
            return Path.Combine(root, "AvaloniaScaffold", Convert.ToHexString(install, 0, 12), "login.json");
        }
    }

    internal static RememberedLogin? Read() {
        if (!OperatingSystem.IsWindows()) return null;
        var path = FileName;
        if (!File.Exists(path)) return null;
        using var file = File.OpenRead(path);
        return JsonSerializer.Deserialize(file, LoginJsonContext.Default.RememberedLogin);
    }

    internal static void Clear() {
        if (!OperatingSystem.IsWindows()) return;
        var path = FileName;
        if (File.Exists(path)) File.Delete(path);
    }

    internal void Save() {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        var path = FileName;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + Guid.NewGuid().ToString("N");
        try {
            using (var file = File.Open(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                JsonSerializer.Serialize(file, this, LoginJsonContext.Default.RememberedLogin);
            File.Move(temporary, path, true);
        } finally { File.Delete(temporary); }
    }
}

[JsonSerializable(typeof(RememberedLogin))]
internal partial class LoginJsonContext : JsonSerializerContext { }
