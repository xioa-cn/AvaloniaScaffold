namespace Scaffold.Logger.LogModels;

public enum LoggerLevel {
    /// <summary>
    /// 跟踪，最细粒度调试信息
    /// </summary>
    Trace = 0,
    /// <summary>
    /// 调试信息
    /// </summary>
    Debug = 1,
    /// <summary>
    /// 常规信息
    /// </summary>
    Info = 2,
    /// <summary>
    /// 警告
    /// </summary>
    Warn = 3,
    /// <summary>
    /// 错误
    /// </summary>
    Error = 4,
    /// <summary>
    /// 致命错误
    /// </summary>
    Fatal = 5
}