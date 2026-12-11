using Scaffold.Common.Package.RustSharp;

namespace Scaffold.Serialization.IniExtensions;

/// <summary>可编辑的整文件快照，绑定读取时的绝对路径、格式及原始字节版本。</summary>
public sealed class IniSnapshot {
    private readonly IniFormat _format;
    private readonly string _path;
    private readonly AtomicFile.ExpectedContent.Existing _version;
    private readonly (string Name, KeyValuePair<string, string>[] Entries)[] _original;
    private readonly Lock _gate = new();
    private bool _committed;

    /// <summary>供单一编辑者修改的配置。提交期间不得并发修改此外层字典或任何内层键值字典。</summary>
    public Dictionary<string, Dictionary<string, string>> Sections { get; }

    /// <summary>创建绑定到一次读取结果的快照。</summary>
    /// <param name="format">读取和提交时使用的 INI 格式。</param>
    /// <param name="path">读取时解析后的绝对文件路径。</param>
    /// <param name="hash">读取文件原始字节的 SHA-256 哈希。</param>
    /// <param name="sections">供调用方编辑的节和键值副本。</param>
    internal IniSnapshot(IniFormat format, string path, byte[] hash,
        Dictionary<string, Dictionary<string, string>> sections) {
        _format = format;
        _path = path;
        _version = new(hash);
        Sections = sections;
        _original = sections.Select(pair => (pair.Key, pair.Value.ToArray())).ToArray();
    }

    /// <summary>提交修改，并拒绝覆盖读取后已被其他写入者改变的文件。</summary>
    /// <returns>提交成功返回 Unit；文件版本冲突、配置无效或写入失败时返回异常。</returns>
    /// <remarks>节和键按格式的名称规则比较，值按原文比较。内容未变时只验证文件原始字节版本；磁盘内容若被改回相同字节会被视为未变。有修改时整文件替换，因此注释和空行不会保留。成功后不可再次提交，需重新读取快照；提交期间不得并发修改 <see cref="Sections"/>。</remarks>
    public Result<Unit, Exception> ReplaceIfUnchanged() {
        lock (_gate) {
            if (_committed) return Result<Unit, Exception>.Err(new InvalidOperationException("快照已提交，请重新读取。"));
            var result = _format.ReplaceCore(_path, Sections, _version, IsUnmodified);
            _committed = result.IsOk;
            return result;
        }
    }

    private bool IsUnmodified() {
        if (_original.Length != Sections.Count) return false;
        foreach (var (name, entries) in _original) {
            if (!Sections.TryGetValue(name, out var current) || current is null ||
                current.Count != entries.Length) return false;
            // 调用方可能替换内层字典并改变其 comparer；按外层字典的名称规则重建索引后再比较。
            if (current.Comparer != Sections.Comparer) {
                var normalized = new Dictionary<string, string>(current.Count, Sections.Comparer);
                foreach (var (key, value) in current) {
                    if (!normalized.TryAdd(key, value)) return false;
                }

                current = normalized;
            }

            foreach (var (key, value) in entries) {
                if (!current.TryGetValue(key, out var candidate) ||
                    !string.Equals(value, candidate, StringComparison.Ordinal)) return false;
            }
        }

        return true;
    }
}