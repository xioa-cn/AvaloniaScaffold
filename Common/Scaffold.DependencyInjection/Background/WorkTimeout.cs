namespace Scaffold.DependencyInjection.Background;

/// <summary>任务中心和定点队列共用的定时器期限校验，按刻度比较以保留毫秒边界附近的精度。</summary>
public static class WorkTimeout {
    /// <summary>检查可选期限是否在一毫秒到 .NET 定时器最大间隔之间。</summary>
    /// <param name="value">null 表示不设置期限。</param>
    /// <returns>未指定或在有效范围内时返回 true。</returns>
    public static bool IsValid(TimeSpan? value) => value is null ||
        value.Value.Ticks is >= TimeSpan.TicksPerMillisecond and <= (uint.MaxValue - 1L) * TimeSpan.TicksPerMillisecond;

    /// <summary>在登记阶段拒绝无效的单轮执行期限。</summary>
    /// <param name="runTimeout">实际生效的单轮超时。</param>
    /// <exception cref="ArgumentOutOfRangeException">期限小于一毫秒或超出定时器范围。</exception>
    public static void Validate(TimeSpan? runTimeout) {
        if (!IsValid(runTimeout))
            throw new ArgumentOutOfRangeException("RunTimeout", runTimeout, "单轮超时必须在 1 至 4294967294 毫秒之间。");
    }
}
