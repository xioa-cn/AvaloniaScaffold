using System;
using System.IO;
using System.Security.Cryptography;

namespace Scaffold.Serialization;

/// <summary>提交时，目标文件的内容或存在状态已不同于读取时的预期。</summary>
public sealed class FileVersionConflictException(string message, Exception? cause = null) : IOException(message, cause);

internal static class AtomicFile {
    internal class ExpectedContent {
        internal static readonly ExpectedContent Missing = new();
        private ExpectedContent() { }
        internal sealed class Existing(byte[] hash) : ExpectedContent {
            internal byte[] Hash { get; } = hash ?? throw new ArgumentNullException(nameof(hash));
        }
    }

    internal static void VerifyExisting(string path, ExpectedContent.Existing expected) {
        using var stream = OpenVerified(path, expected);
    }

    private static FileStream OpenVerified(string path, ExpectedContent.Existing expected) {
        FileStream stream;
        try { stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete); }
        catch (IOException error) when (error is FileNotFoundException or DirectoryNotFoundException) {
            throw new FileVersionConflictException("文件在编辑期间已删除，请重新读取。", error);
        }
        try {
            if (!SHA256.HashData(stream).AsSpan().SequenceEqual(expected.Hash))
                throw new FileVersionConflictException("文件在编辑期间已修改，请重新读取。");
            return stream;
        } catch { stream.Dispose(); throw; }
    }

    internal static void Write(string path, byte[] data, ExpectedContent? expected = null) {
        var directory = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(directory);
        var temporary = Path.Combine(directory, Path.GetRandomFileName());
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        var stream = new FileStream(temporary, options);
        try {
            using (stream) {
                stream.Write(data);
                stream.Flush(flushToDisk: true);
            }
            if (expected == ExpectedContent.Missing) {
                try { File.Move(temporary, path); }
                catch (IOException error) when (File.Exists(path)) {
                    throw new FileVersionConflictException("目标文件已被创建，请重新读取。", error);
                }
                return;
            }
            using var current = expected is null ? null : OpenVerified(path, (ExpectedContent.Existing)expected);
            if (current is not null || File.Exists(path)) {
                if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(temporary, File.GetUnixFileMode(path));
                File.Replace(temporary, path, null);
            } else File.Move(temporary, path);
        } catch (Exception failure) {
            try { File.Delete(temporary); }
            catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException) {
                failure.Data["TemporaryFileCleanupError"] = cleanup;
            }
            throw;
        }
    }
}
