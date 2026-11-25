using Microsoft.Extensions.Logging;

namespace Scaffold.Logger;

internal static class LogChannelCategories {
    internal const string Console = "Scaffold.Channels.ConsoleOnly.";
    internal const string File = "Scaffold.Channels.FileOnly.";
}

public sealed class LogChannels<T>(ILoggerFactory factory) {
    public ILogger ConsoleOnly { get; } = factory.CreateLogger(LogChannelCategories.Console + typeof(T).FullName);
    public ILogger FileOnly { get; } = factory.CreateLogger(LogChannelCategories.File + typeof(T).FullName);
}
