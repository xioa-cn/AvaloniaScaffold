using System;
using MessagePack;
using Scaffold.Common.Package.RustSharp;

namespace Scaffold.Serialization.MessagePackExtensions;

public static class MessagePackExtensions {
    public static Result<byte[], Exception> ToMessagePack<T>(this T obj,
        MessagePackSerializerOptions? messagePackSerializerOptions = null) {
        try {
            var bytes = MessagePackSerializer.Serialize(obj,
                messagePackSerializerOptions ?? MessagePackSerializerOptions.Default);
            return Result<byte[], Exception>.Ok(bytes);
        }
        catch (Exception exception) {
            return Result<byte[], Exception>.Err(exception);
        }
    }

    public static Result<T, Exception> MessagePackToModel<T>(this byte[] bytes,
        MessagePackSerializerOptions? messagePackSerializerOptions = null)
        where T : notnull {
        try {
            ArgumentNullException.ThrowIfNull(bytes);
            var model = MessagePackSerializer.Deserialize<T>(bytes,
                messagePackSerializerOptions ?? MessagePackSerializerOptions.Default);
            return Result<T, Exception>.Ok(model);
        }
        catch (Exception exception) {
            return Result<T, Exception>.Err(exception);
        }
    }
}