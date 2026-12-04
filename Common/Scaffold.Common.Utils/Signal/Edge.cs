namespace Scaffold.Common.Utils.Signal;

public enum Edge {
    /// <summary>
    /// 上升沿
    /// </summary>
    Rising,

    /// <summary>
    /// 下降沿
    /// </summary>
    Falling,

    /// <summary>连续两次采样均为高电平，不是上升沿。</summary>
    True,

    /// <summary>连续两次采样均为低电平，不是下降沿。</summary>
    False,

    /// <summary>缺少采样值，暂时无法判断电平变化。</summary>
    None
}