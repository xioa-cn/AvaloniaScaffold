using System;
using System.IO;
using MessagePack;
using Scaffold.Common.Package.RustSharp;

namespace Scaffold.Serialization.MessagePackExtensions;
/// <summary>
/// `.mp`、`.mpk`、`.msgpack`、`.mpac`、`.bin`
/// </summary>
public static class MessagePackSerialization {
    public static Result<T, Exception> ReadMessagePack<T>(string filePath,
        MessagePackSerializerOptions? messagePackSerializerOptions = null)
        where T : notnull {
        try {
            ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
            using var stream = File.OpenRead(filePath);
            var model = MessagePackSerializer.Deserialize<T>(stream,
                messagePackSerializerOptions ?? MessagePackSerializerOptions.Default);
            return Result<T, Exception>.Ok(model);
        }
        catch (Exception exception) {
            return Result<T, Exception>.Err(exception);
        }
    }

    public static Result<Unit, Exception> WriteMessagePack<T>(this T obj, string filePath,
        MessagePackSerializerOptions? messagePackSerializerOptions = null) {
        try {
            ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
            var fullPath = Path.GetFullPath(filePath);
            var bytes = MessagePackSerializer.Serialize(obj,
                messagePackSerializerOptions ?? MessagePackSerializerOptions.Default);
            AtomicFile.Write(fullPath, bytes);
            return Result<Unit, Exception>.Ok(Unit.Value);
        }
        catch (Exception exception) {
            return Result<Unit, Exception>.Err(exception);
        }
    }
}