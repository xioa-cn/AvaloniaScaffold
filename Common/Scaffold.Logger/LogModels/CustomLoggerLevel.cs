namespace Scaffold.Logger.LogModels;

public class CustomLoggerLevel {
    /// <summary>
    /// 等级数值，用于优先级比较（数值越大越严重）
    /// </summary>
    public int Value { get; set; }

    /// <summary>
    /// 等级英文标识
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// 中文显示名称
    /// </summary>
    public string ChineseName { get; set; } = string.Empty;


    /// <summary>
    /// 从内置枚举构造
    /// </summary>
    public static CustomLoggerLevel FromEnum(LoggerLevel level) {
        return level switch {
            LoggerLevel.Trace => new CustomLoggerLevel { Value = 0, Name = "Trace", ChineseName = "跟踪" },
            LoggerLevel.Debug => new CustomLoggerLevel { Value = 1, Name = "Debug", ChineseName = "调试" },
            LoggerLevel.Info => new CustomLoggerLevel { Value = 2, Name = "Info", ChineseName = "信息" },
            LoggerLevel.Warn => new CustomLoggerLevel { Value = 3, Name = "Warn", ChineseName = "警告" },
            LoggerLevel.Error => new CustomLoggerLevel { Value = 4, Name = "Error", ChineseName = "错误" },
            LoggerLevel.Fatal => new CustomLoggerLevel { Value = 5, Name = "Fatal", ChineseName = "致命" },
            _ => new CustomLoggerLevel { Value = -1, Name = "Unknown", ChineseName = "未知" }
        };
    }

    /// <summary>
    /// 快速创建自定义等级
    /// </summary>
    public static CustomLoggerLevel Create(int value, string name, string chineseName) {
        return new CustomLoggerLevel {
            Value = value,
            Name = name,
            ChineseName = chineseName
        };
    }

    // 比较优先级
    public static bool operator >=(CustomLoggerLevel left, CustomLoggerLevel right) => left.Value >= right.Value;
    public static bool operator <=(CustomLoggerLevel left, CustomLoggerLevel right) => left.Value <= right.Value;
    public static bool operator >(CustomLoggerLevel left, CustomLoggerLevel right) => left.Value > right.Value;
    public static bool operator <(CustomLoggerLevel left, CustomLoggerLevel right) => left.Value < right.Value;
}