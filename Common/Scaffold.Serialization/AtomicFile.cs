using System;
using System.IO;

namespace Scaffold.Serialization;

internal static class AtomicFile {
    internal static void Write(string path, byte[] data) {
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
            if (File.Exists(path)) {
                if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(temporary, File.GetUnixFileMode(path));
                File.Replace(temporary, path, null);
            } else File.Move(temporary, path);
        } finally {
            File.Delete(temporary);
        }
    }
}
