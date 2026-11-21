using System.Security.Cryptography;

namespace Scaffold.Foundation.Views.ViewModels;

internal sealed record RememberedLogin(string Account, string Password, bool Automatic) {
    public override string ToString() => nameof(RememberedLogin);
    private static readonly string FileName = Path.Combine(AppContext.BaseDirectory, "login.bin");

    internal static RememberedLogin? Read() {
        if (!OperatingSystem.IsWindows() || !File.Exists(FileName)) return null;
        var bytes = ProtectedData.Unprotect(File.ReadAllBytes(FileName), null, DataProtectionScope.CurrentUser);
        try {
            using var reader = new BinaryReader(new MemoryStream(bytes));
            return new(reader.ReadString(), reader.ReadString(), reader.ReadBoolean());
        } finally { CryptographicOperations.ZeroMemory(bytes); }
    }

    internal static void Clear() {
        if (File.Exists(FileName)) File.Delete(FileName);
    }

    internal void Save() {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer);
        writer.Write(Account);
        writer.Write(Password);
        writer.Write(Automatic);
        writer.Flush();
        byte[] encrypted;
        var plaintext = buffer.ToArray();
        try { encrypted = ProtectedData.Protect(plaintext, null, DataProtectionScope.CurrentUser); }
        finally {
            CryptographicOperations.ZeroMemory(plaintext);
            CryptographicOperations.ZeroMemory(buffer.GetBuffer());
        }
        Directory.CreateDirectory(Path.GetDirectoryName(FileName)!);
        var temporary = FileName + Guid.NewGuid().ToString("N");
        try {
            File.WriteAllBytes(temporary, encrypted);
            File.Move(temporary, FileName, true);
        } finally { File.Delete(temporary); }
    }
}
