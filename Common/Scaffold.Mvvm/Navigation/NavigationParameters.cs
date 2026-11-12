using System.Collections;
using System.Globalization;

namespace Scaffold.Mvvm.Navigation;

/// <summary>保存有序、允许同名多值的导航参数，支持 URI 查询字符串和强类型对象。</summary>
public partial class NavigationParameters : IEnumerable<KeyValuePair<string, object?>> {
    private readonly List<KeyValuePair<string, object?>> _entries = new();

    /// <summary>创建空参数集合。</summary>
    public NavigationParameters() { }

    /// <summary>解析可带问号的查询字符串；保留重复键，百分号解码，字面加号不转换为空格。</summary>
    /// <param name="query">形如 ?id=1&amp;tag=a&amp;tag=b 的查询字符串，不是完整 URI；null 或空白创建空集合。</param>
    public NavigationParameters(string? query) {
        if (string.IsNullOrWhiteSpace(query)) { return; }
        foreach (var entry in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)) {
            var separator = entry.IndexOf('=');
            if (separator < 0) { continue; }
            Add(Uri.UnescapeDataString(entry[..separator]), Uri.UnescapeDataString(entry[(separator + 1)..]));
        }
    }

    /// <summary>复制参数条目，保留顺序和重复键，不深克隆参数对象。</summary>
    /// <param name="parameters">要复制的参数条目；集合不能为 null，参数值可以为 null。</param>
    public NavigationParameters(IEnumerable<KeyValuePair<string, object?>> parameters) => FromParameters(parameters);

    /// <summary>获取第一个同名值，缺失时返回 null；设置时替换全部同名值以兼容现有调用。</summary>
    /// <param name="key">区分大小写的参数名称。</param>
    public object? this[string key] {
        get => GetValue<object>(key);
        set {
            ArgumentNullException.ThrowIfNull(key);
            _entries.RemoveAll(entry => entry.Key == key);
            Add(key, value);
        }
    }

    /// <summary>获取参数条目数量，包含重复键。</summary>
    public int Count => _entries.Count;
    /// <summary>按条目顺序获取参数名称，包含重复键。</summary>
    public IEnumerable<string> Keys => _entries.Select(entry => entry.Key);
    /// <summary>按条目顺序获取全部原始值。</summary>
    public IEnumerable<object?> Values => _entries.Select(entry => entry.Value);

    /// <summary>追加参数；名称区分大小写，允许空名称和重复名称。</summary>
    /// <param name="key">参数名称，不能为 null；允许空字符串。</param>
    /// <param name="value">参数值，可为任意强类型对象或 null；不会克隆对象。</param>
    public void Add(string key, object? value) {
        ArgumentNullException.ThrowIfNull(key);
        _entries.Add(new KeyValuePair<string, object?>(key, value));
    }

    /// <summary>追加其他集合的全部条目；传入自身时使用快照。</summary>
    /// <param name="parameters">待追加的参数条目，不能为 null；同名条目保留，不覆盖原值。</param>
    public void FromParameters(IEnumerable<KeyValuePair<string, object?>> parameters) {
        ArgumentNullException.ThrowIfNull(parameters);
        foreach (var parameter in parameters.ToArray()) { Add(parameter.Key, parameter.Value); }
    }

    /// <summary>判断是否包含指定名称。</summary>
    /// <param name="key">区分大小写的参数名称。</param>
    /// <returns>存在至少一个同名条目时返回 true，包括值为 null 的条目。</returns>
    public bool ContainsKey(string key) => _entries.Any(entry => entry.Key == key);

    /// <summary>尝试读取第一个同名原始值，返回值区分缺失和已存在的 null。</summary>
    /// <param name="key">区分大小写的参数名称。</param>
    /// <param name="value">找到时输出第一个同名值；未找到时输出 null。</param>
    /// <returns>是否存在同名条目，不受条目值是否为 null 影响。</returns>
    public bool TryGetValue(string key, out object? value) => TryGetValue<object>(key, out value);

    /// <summary>读取第一个同名参数；缺失返回默认值，无法转换时抛出异常。</summary>
    /// <typeparam name="T">目标类型；支持可直接赋值的对象、基础类型及枚举转换。</typeparam>
    /// <param name="key">区分大小写的参数名称。</param>
    /// <returns>转换后的第一个同名值；缺失或原值为 null 时返回 default(T)。</returns>
    public T? GetValue<T>(string key) {
        foreach (var entry in _entries) {
            if (entry.Key == key) { return ConvertValue<T>(entry.Value); }
        }
        return default;
    }

    /// <summary>按添加顺序读取全部同名参数；无法转换时抛出异常。</summary>
    /// <typeparam name="T">每个参数值的目标类型。</typeparam>
    /// <param name="key">区分大小写的参数名称。</param>
    /// <returns>延迟枚举的同名参数值；缺失时为空序列。</returns>
    public IEnumerable<T?> GetValues<T>(string key) {
        foreach (var entry in _entries) {
            if (entry.Key == key) { yield return ConvertValue<T>(entry.Value); }
        }
    }

    /// <summary>尝试读取并转换第一个同名参数；缺失或格式、类型不匹配时返回 false。</summary>
    /// <typeparam name="T">目标类型；支持直接赋值、基础类型及枚举转换。</typeparam>
    /// <param name="key">区分大小写的参数名称。</param>
    /// <param name="value">成功时输出转换结果，失败时输出 default(T)；不会跳过第一个同名值尝试后续条目。</param>
    /// <returns>找到第一个同名条目且成功转换时返回 true；原值为 null 时也视为成功。</returns>
    public bool TryGetValue<T>(string key, out T? value) {
        foreach (var entry in _entries) {
            if (entry.Key != key) { continue; }
            try {
                value = ConvertValue<T>(entry.Value);
                return true;
            } catch (Exception error) when (error is InvalidCastException or FormatException or OverflowException or ArgumentException) {
                break;
            }
        }
        value = default;
        return false;
    }

    /// <summary>生成以问号开头的转义查询字符串；空集合返回空字符串，null 值输出为空值。</summary>
    /// <returns>按条目顺序生成的百分号转义查询字符串；对象值使用固定区域性的字符串表示，不进行对象序列化。</returns>
    public override string ToString() => Count == 0 ? string.Empty : "?" + string.Join("&", _entries.Select(entry =>
        Uri.EscapeDataString(entry.Key) + "=" + Uri.EscapeDataString(Convert.ToString(entry.Value, CultureInfo.InvariantCulture) ?? string.Empty)));

    /// <summary>按插入顺序枚举参数。</summary>
    /// <returns>包含所有条目及重复键的枚举器。</returns>
    public IEnumerator<KeyValuePair<string, object?>> GetEnumerator() => _entries.GetEnumerator();

    /// <summary>提供非泛型枚举。</summary>
    /// <returns>按插入顺序遍历参数条目的枚举器。</returns>
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>使用直接赋值、基础类型或枚举转换，不扫描程序集、不创建反射转换器。</summary>
    /// <typeparam name="T">转换后的目标类型。</typeparam>
    /// <param name="value">原始参数值，可为 null。</param>
    /// <returns>转换结果；null 对应 default(T)。</returns>
    private static T? ConvertValue<T>(object? value) {
        if (value is T typed) { return typed; }
        if (value is null) { return default; }
        var targetType = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
        if (targetType.IsEnum) {
            return (T)(value is string text ? Enum.Parse(targetType, text, true) : Enum.ToObject(targetType, value));
        }
        return (T)Convert.ChangeType(value, targetType, CultureInfo.InvariantCulture);
    }
}