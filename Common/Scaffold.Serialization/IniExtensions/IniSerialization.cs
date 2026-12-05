using System.Text;
using System.Security.Cryptography;
using Scaffold.Common.Package.RustSharp;

namespace Scaffold.Serialization.IniExtensions;

/// <summary>按文件、节或键读写 INI 配置。文件路径、节名、键名和值均可使用中文。</summary>
/// <remarks>无 BOM 的输入按 UTF-8 解码，有 BOM 时识别对应的 Unicode 编码。局部编辑保留原 BOM 和换行；新建和整文件替换使用无 BOM 的 UTF-8。读写采用原子文件替换，但互斥量只协调使用本实现且路径名一致的写入者，不能代替跨进程事务或阻止外部程序直接改文件。</remarks>
public static class IniSerialization {
    private static readonly IniFormat Default = new();

    /// <inheritdoc cref="IniFormat.ReadIni"/>
    public static Result<Dictionary<string, Dictionary<string, string>>, Exception> ReadIni(string filePath) => Default.ReadIni(filePath);
    /// <inheritdoc cref="IniFormat.ReadIniSnapshot"/>
    public static Result<IniSnapshot, Exception> ReadIniSnapshot(string filePath) => Default.ReadIniSnapshot(filePath);
    /// <summary>兼容旧名称。将完整覆盖文件，不保留注释；新代码建议使用 ReplaceIni。</summary>
    /// <param name="filePath">目标 INI 文件路径。</param>
    /// <param name="sections">要写入的节和键值；空节名表示全局配置。</param>
    /// <returns>写入成功返回 Unit；验证或文件操作失败时返回异常。</returns>
    public static Result<Unit, Exception> WriteIni(string filePath, IReadOnlyDictionary<string, Dictionary<string, string>> sections) => ReplaceIni(filePath, sections);
    /// <inheritdoc cref="IniFormat.ReplaceIni"/>
    public static Result<Unit, Exception> ReplaceIni(string filePath, IReadOnlyDictionary<string, Dictionary<string, string>> sections) => Default.ReplaceIni(filePath, sections);
    /// <inheritdoc cref="IniFormat.ReadSection"/>
    public static Result<Dictionary<string, string>, Exception> ReadSection(string filePath, string section) => Default.ReadSection(filePath, section);
    /// <summary>兼容旧名称。替换整个节并删除未提供的旧键；新代码建议使用 ReplaceSection。</summary>
    /// <param name="filePath">目标 INI 文件路径。</param>
    /// <param name="section">要替换的节名；空字符串表示全局配置。</param>
    /// <param name="values">该节完整的键值集合。</param>
    /// <returns>写入成功返回 Unit；验证或文件操作失败时返回异常。</returns>
    public static Result<Unit, Exception> WriteSection(string filePath, string section, IReadOnlyDictionary<string, string> values) => ReplaceSection(filePath, section, values);
    /// <inheritdoc cref="IniFormat.ReplaceSection"/>
    public static Result<Unit, Exception> ReplaceSection(string filePath, string section, IReadOnlyDictionary<string, string> values) => Default.ReplaceSection(filePath, section, values);
    /// <inheritdoc cref="IniFormat.ReadKey"/>
    public static Result<string, Exception> ReadKey(string filePath, string section, string key) => Default.ReadKey(filePath, section, key);
    /// <inheritdoc cref="IniFormat.WriteKey"/>
    public static Result<Unit, Exception> WriteKey(string filePath, string section, string key, string value) => Default.WriteKey(filePath, section, key, value);
}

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
    internal IniSnapshot(IniFormat format, string path, byte[] hash, Dictionary<string, Dictionary<string, string>> sections) {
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
            if (!Sections.TryGetValue(name, out var current) || current is null || current.Count != entries.Length) return false;
            // 调用方可能替换内层字典并改变其 comparer；按外层字典的名称规则重建索引后再比较。
            if (current.Comparer != Sections.Comparer) {
                var normalized = new Dictionary<string, string>(current.Count, Sections.Comparer);
                foreach (var (key, value) in current) {
                    if (!normalized.TryAdd(key, value)) return false;
                }
                current = normalized;
            }
            foreach (var (key, value) in entries) {
                if (!current.TryGetValue(key, out var candidate) || !string.Equals(value, candidate, StringComparison.Ordinal)) return false;
            }
        }
        return true;
    }
}

/// <summary>按指定编码和名称比较规则读写 INI。对同一文件应始终使用同一套格式。</summary>
/// <remarks>值为单行原文：不解释行尾注释、引号转义或 %变量%。以 ; 或 # 开头的独立注释行仍受支持。重复节或重复键会使读取失败；键名首尾空白会被去除，值则保留等号之后的原始文本。整文件替换使用当前平台换行符且不写 BOM，局部编辑保留原文件的 BOM、各行换行符和末尾换行状态。</remarks>
public sealed class IniFormat {
    private readonly StringComparer Names;
    private readonly Encoding _encoding;
    private static readonly Encoding[] StrictBomEncodings = [
        new UTF32Encoding(false, true, true), new UTF32Encoding(true, true, true),
        new UTF8Encoding(true, true), new UnicodeEncoding(false, true, true), new UnicodeEncoding(true, true, true)
    ];

    /// <summary>同一命名互斥量作用域内，使用同一绝对路径字符串的调用共用写锁。</summary>
    /// <remarks>该锁只协调使用本方法且路径规范化结果相同的写入者；符号链接、挂载别名、不同路径大小写形式及直接写文件的外部程序可能绕过锁。SHA-256 将路径映射为固定长度的互斥量名。遗弃的互斥量在获取时仍归当前线程所有；文件通过同目录临时文件替换，目标不会因进程在写临时文件时退出而暴露半份内容。</remarks>
    /// <param name="filePath">用于确定互斥量名称的文件路径。</param>
    /// <param name="write">接收绝对路径并执行受锁保护的写入操作。</param>
    private static void WithWriteLock(string filePath, Action<string> write) {
        var path = Path.GetFullPath(filePath);
        var name = OperatingSystem.IsWindows() ? path.ToUpperInvariant() : path;
        var hash = System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(name));
        using var gate = new Mutex(false, "Scaffold.Ini." + Convert.ToHexString(hash));
        try { gate.WaitOne(); }
        catch (AbandonedMutexException) { }
        try {
            write(path);
        } finally {
            gate.ReleaseMutex();
        }
    }

    /// <summary>创建可配置编码和名称大小写规则的 INI 读写器。</summary>
    /// <param name="encoding">无 BOM 文件的读取编码及新建/整文件替换时的保存编码，默认 UTF-8。局部编辑保留检测到的 Unicode BOM 和编码；不能表示的字符会作为错误返回。</param>
    /// <param name="caseSensitive">是否区分节名和键名的大小写；默认不区分。</param>
    /// <remarks>应始终用相同的格式实例规则读写同一文件，避免编码或名称比较规则不一致。</remarks>
    public IniFormat(Encoding? encoding = null, bool caseSensitive = false) {
        _encoding = (Encoding)(encoding ?? Encoding.UTF8).Clone();
        _encoding.EncoderFallback = EncoderFallback.ExceptionFallback;
        _encoding.DecoderFallback = DecoderFallback.ExceptionFallback;
        Names = caseSensitive ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;
    }

    /// <summary>创建使用中文 Windows 代码页 936 的格式，不修改进程全局编码提供程序。</summary>
    /// <param name="caseSensitive">是否区分节名和键名的大小写。</param>
    /// <returns>使用 GBK 编码的 INI 格式；平台未提供代码页支持时抛出 <see cref="NotSupportedException"/>。</returns>
    public static IniFormat Gbk(bool caseSensitive = false) => new(CodePagesEncodingProvider.Instance.GetEncoding(936)
        ?? throw new NotSupportedException("当前环境未提供 GBK 编码。"), caseSensitive);

    /// <summary>读取完整配置，只返回数据，不返回注释和空行。</summary>
    /// <param name="filePath">已存在的 INI 文件路径，例如“配置/设备.ini”。</param>
    /// <returns>成功时返回“节名 → 键值字典”；首个节之前的键归入空字符串节。读取或解析失败时返回异常。</returns>
    public Result<Dictionary<string, Dictionary<string, string>>, Exception> ReadIni(string filePath) =>
        Capture(() => CopySections(Load(filePath)));

    private Dictionary<string, Dictionary<string, string>> CopySections(Document doc) => doc.Sections.ToDictionary(pair => pair.Key,
        pair => pair.Value.Keys.ToDictionary(key => key.Key, key => key.Value.Value, Names), Names);

    /// <summary>读取现有文件的可编辑快照。修改 Sections 后使用 ReplaceIfUnchanged 提交，避免无条件覆盖读取后的更新。</summary>
    /// <param name="filePath">已存在的 INI 文件路径。</param>
    /// <returns>成功时返回绑定文件版本的快照；文件无法读取或解析时返回异常。</returns>
    public Result<IniSnapshot, Exception> ReadIniSnapshot(string filePath) => Capture(() => {
        var path = Path.GetFullPath(filePath);
        var (doc, hash) = LoadVersioned(path);
        return new IniSnapshot(this, path, hash, CopySections(doc));
    });

    /// <summary>无条件替换整个文件。原有注释、空行和未提供的节不会保留。基于旧内容编辑时请使用 <see cref="ReadIniSnapshot"/>。</summary>
    /// <param name="filePath">目标文件路径；文件或父目录不存在时创建。</param>
    /// <param name="sections">外层键为节名，内层键值为配置项；使用空字符串节名表示节外的全局配置。</param>
    /// <returns>成功返回 Unit；名称重复、内容不合法或写入失败时返回异常。</returns>
    public Result<Unit, Exception> ReplaceIni(string filePath, IReadOnlyDictionary<string, Dictionary<string, string>> sections) =>
        ReplaceCore(filePath, sections, null);

    internal Result<Unit, Exception> ReplaceCore(string filePath, IReadOnlyDictionary<string, Dictionary<string, string>> sections, AtomicFile.ExpectedContent.Existing? expected, Func<bool>? isUnmodified = null) =>
        Capture(() => {
            if (expected is not null && isUnmodified?.Invoke() == true) {
                WithWriteLock(filePath, path => AtomicFile.VerifyExisting(path, expected));
                return Unit.Value;
            }
            var lines = new List<string>();
            // 全局键没有节标题，必须写在所有 [节名] 之前，否则再次读取时会被归入上一节。
            foreach (var (section, values) in sections.OrderBy(pair => pair.Key.Length != 0)) {
                ValidateSection(section);
                if (section.Length != 0) lines.Add($"[{section}]");
                foreach (var (key, value) in values) {
                    ValidateEntry(key, value);
                    lines.Add($"{key}={value}");
                }
            }
            // 用与读取相同的规则检查整份输出；例如输入字典允许的大小写不同的同名键，在这里会被拒绝。
            _ = Parse(lines.Select(text => new TextLine(text)).ToList());
            WithWriteLock(filePath, path => Save(path, lines, expected));
            return Unit.Value;
        });

    /// <summary>读取一个节的所有键值，返回的字典可以独立修改，不会自动回写文件。</summary>
    /// <param name="filePath">待读取的 INI 文件路径。</param>
    /// <param name="section">不含方括号的节名，如“设备”；空字符串表示全局配置。</param>
    /// <returns>成功返回键值字典；节不存在、文件无法读取或解析时，错误结果包含相应异常。</returns>
    public Result<Dictionary<string, string>, Exception> ReadSection(string filePath, string section) =>
        Capture(() => Load(filePath).Sections[section].Keys.ToDictionary(pair => pair.Key, pair => pair.Value.Value, Names));

    /// <summary>整体替换一个节的键值，保留其他节、原有独立注释行和空行。</summary>
    /// <param name="filePath">目标 INI 文件路径；不存在时创建。</param>
    /// <param name="section">要替换或新增的节名，不带方括号；空字符串表示全局配置。</param>
    /// <param name="values">该节的完整键值集合。未提供的旧键会被删除；若只改一个键，请用 <see cref="WriteKey"/>。</param>
    /// <returns>成功返回 Unit；输入无效、原文件无法解析或保存失败时返回异常。</returns>
    public Result<Unit, Exception> ReplaceSection(string filePath, string section, IReadOnlyDictionary<string, string> values) =>
        Edit(filePath, section, (lines, target) => {
            var replacement = new Dictionary<string, string>(Names);
            foreach (var (key, value) in values) {
                ValidateEntry(key, value);
                replacement.Add(key, value);
            }
            var insertAt = target.InsertIndex;
            // 从后向前处理，删除一行不会影响尚未处理的旧行号。每删一行，节末插入位置也要前移。
            foreach (var (key, entry) in target.Keys.OrderByDescending(pair => pair.Value.Line)) {
                if (replacement.Remove(key, out var value)) lines[entry.Line] = lines[entry.Line].WithValue(value);
                else { lines.RemoveAt(entry.Line); insertAt--; }
            }
            // 已在原位更新的键已从 replacement 移除，剩余的都是应追加到节末的新键。
            lines.InsertRange(insertAt, replacement.Select(pair => new TextLine($"{pair.Key}={pair.Value}")));
        });

    /// <summary>读取指定节中的一个键，可区分“键不存在”和“键存在但值为空”。</summary>
    /// <param name="filePath">待读取的 INI 文件路径。</param>
    /// <param name="section">不含方括号的节名；空字符串表示全局配置。</param>
    /// <param name="key">键名，如“设备名称”。节名与键名使用当前格式的大小写规则。</param>
    /// <returns>成功返回第一个等号之后的字符串（可能为空）；文件、节或键不存在等错误通过 Result 的错误分支返回。</returns>
    public Result<string, Exception> ReadKey(string filePath, string section, string key) =>
        Capture(() => Load(filePath).Sections[section].Keys[key].Value);

    /// <summary>新增或更新一个键，不移除同节的其他键。已有键在原行更新，新键插入节末。</summary>
    /// <param name="filePath">目标 INI 文件路径；不存在时创建。</param>
    /// <param name="section">目标节名；不存在时新增，空字符串表示全局配置。</param>
    /// <param name="key">要写入的键名，如“设备名称”，不能包含等号或换行。</param>
    /// <param name="value">单行文本，可为空字符串，可包含中文、空格、等号、分号和井号。</param>
    /// <returns>成功返回 Unit；输入无效、原文件无法解析或写入失败时返回异常。</returns>
    public Result<Unit, Exception> WriteKey(string filePath, string section, string key, string value) =>
        Edit(filePath, section, (lines, target) => {
            ValidateEntry(key, value);
            if (target.Keys.TryGetValue(key, out var entry)) lines[entry.Line] = lines[entry.Line].WithValue(value);
            else lines.Insert(target.InsertIndex, new TextLine($"{key}={value}"));
        });

    // 插入位置在最后一个键之后（空节则是标题之后），避免将新键插到下一节的前导注释中。
    private sealed class Section(StringComparer names) {
        public int InsertIndex { get; set; }
        public Dictionary<string, (int Line, string Value)> Keys { get; } = new(names);
    }

    private readonly record struct TextLine(string Text, string? Ending = null) {
        public TextLine WithValue(string value) {
            var separator = Text.IndexOf('=');
            if (separator < 0) throw new FormatException("INI 键行缺少 =。");
            return this with { Text = string.Concat(Text.AsSpan(0, separator + 1), value.AsSpan()) };
        }
    }

    private sealed record Document(List<TextLine> Lines, Dictionary<string, Section> Sections) {
        public Encoding? BomEncoding { get; init; }
        public string NewLine { get; init; } = Environment.NewLine;
        public bool FinalNewLine { get; init; } = true;
    }

    /// <summary>为原始文本建立节和键的索引，重复项报错而不是静默覆盖。</summary>
    /// <param name="lines">不含行尾换行符的文本行；注释和空行保留在列表中，但不进入键值索引。</param>
    private Document Parse(List<TextLine> lines) {
        var current = new Section(Names);
        var sections = new Dictionary<string, Section>(Names) { [string.Empty] = current };
        for (var index = 0; index < lines.Count; index++) {
            var raw = lines[index].Text;
            var text = raw.Trim();
            if (text.Length == 0 || text[0] is ';' or '#') continue;
            if (text[0] == '[') {
                if (text[^1] != ']') throw new FormatException($"第 {index + 1} 行缺少节名结束符 ]。");
                var name = text[1..^1].Trim();
                ValidateSection(name);
                current = new Section(Names) { InsertIndex = index + 1 };
                if (!sections.TryAdd(name, current)) throw new FormatException($"第 {index + 1} 行节名重复或为空：{name}");
            } else {
                // 只按第一个等号分隔。用原始行取值，不会误删中文值前后的空格，也不会把值中的 ; 或 # 当成注释。
                var separator = raw.IndexOf('=');
                if (separator < 0) throw new FormatException($"第 {index + 1} 行缺少 =。");
                var key = raw[..separator].Trim();
                ValidateKey(key);
                current.InsertIndex = index + 1;
                if (!current.Keys.TryAdd(key, (index, raw[(separator + 1)..])))
                    throw new FormatException($"第 {index + 1} 行键名重复：{key}");
            }
        }
        if (sections[string.Empty].Keys.Count == 0) sections.Remove(string.Empty);
        return new(lines, sections);
    }

    /// <summary>持有按绝对路径命名的互斥量执行写入操作。</summary>
    /// <param name="filePath">待修改的文件路径。</param>
    /// <param name="sectionName">目标节名；空字符串表示全局配置。</param>
    /// <param name="update">接收原始文本行和目标节索引，并在内存中应用局部修改的操作。</param>
    /// <returns>修改和保存成功返回 Unit；读取、验证或文件操作失败时返回异常。</returns>
    private Result<Unit, Exception> Edit(string filePath, string sectionName, Action<List<TextLine>, Section> update) =>
        Capture(() => {
            ValidateSection(sectionName);
            WithWriteLock(filePath, path => {
                Document doc;
                var expected = AtomicFile.ExpectedContent.Missing;
                // 仅文件或目录不存在时从空文档开始；格式、解码或权限错误不能当成“空配置”再覆盖。
                try {
                    var versioned = LoadVersioned(path);
                    doc = versioned.Document;
                    expected = new AtomicFile.ExpectedContent.Existing(versioned.Hash);
                }
                catch (FileNotFoundException) { doc = Parse([]); }
                catch (DirectoryNotFoundException) { doc = Parse([]); }
                if (!doc.Sections.TryGetValue(sectionName, out var section)) {
                    if (sectionName.Length != 0) doc.Lines.Add(new TextLine($"[{sectionName}]"));
                    section = new Section(Names) { InsertIndex = sectionName.Length == 0 ? 0 : doc.Lines.Count };
                }
                update(doc.Lines, section);
                SaveEdit(path, doc, expected);
            });
            return Unit.Value;
        });

    /// <summary>识别输入编码后逐行读取，构建可查询和局部更新的文档。</summary>
    /// <param name="path">源文件路径；读取期间允许其他调用原子替换路径指向的文件。</param>
    private Document Load(string path) {
        using var source = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        return ReadDocument(source);
    }

    private (Document Document, byte[] Hash) LoadVersioned(string path) {
        using var source = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var document = ReadDocument(source, hash);
        return (document, hash.GetHashAndReset());
    }

    /// <summary>从流中增量解码文本、保留原始行尾，并可选地计算原始字节哈希。</summary>
    /// <param name="stream">待读取的可读流；本方法不负责释放该流。</param>
    /// <param name="hash">可选的增量哈希器；传入时将包含 BOM 在内的原始字节追加到哈希中。</param>
    /// <returns>包含原始行、解析索引、编码和换行信息的文档。</returns>
    private Document ReadDocument(Stream stream, IncrementalHash? hash = null) {
        var bytes = new byte[4096];
        var length = stream.ReadAtLeast(bytes, 4, throwOnEndOfStream: false);
        Encoding? bom = null;
        // UTF-32 的前缀与 UTF-16LE BOM 重叠，因此按 UTF-32 优先的顺序匹配。
        foreach (var candidate in StrictBomEncodings) {
            if (!bytes.AsSpan(0, length).StartsWith(candidate.Preamble)) continue;
            bom = candidate;
            break;
        }
        var encoding = bom ?? _encoding;
        var decoder = encoding.GetDecoder();
        var chars = new char[encoding.GetMaxCharCount(bytes.Length)];
        var skip = bom?.Preamble.Length ?? 0;
        var lines = new List<TextLine>();
        var line = new StringBuilder();
        string? firstEnding = null;
        bool pendingCr = false;
        // 将 CRLF 作为一个行尾处理，同时也兼容单独的 CR 和 LF。
        void FinishLine(string ending) {
            firstEnding ??= ending;
            lines.Add(new TextLine(line.ToString(), ending));
            line.Clear();
        }
        while (true) {
            hash?.AppendData(bytes, 0, length);
            var count = decoder.GetChars(bytes, skip, length - skip, chars, 0, flush: length == 0);
            for (var index = 0; index < count; index++) {
                var ch = chars[index];
                if (pendingCr) {
                    FinishLine(ch == '\n' ? "\r\n" : "\r");
                    pendingCr = false;
                    if (ch == '\n') continue;
                }
                if (ch == '\r') pendingCr = true;
                else if (ch == '\n') FinishLine("\n");
                else line.Append(ch);
            }
            if (length == 0) break;
            skip = 0;
            length = stream.Read(bytes);
        }
        if (pendingCr) FinishLine("\r");
        else if (line.Length != 0) lines.Add(new TextLine(line.ToString()));
        return Parse(lines) with { BomEncoding = bom, NewLine = firstEnding ?? Environment.NewLine,
            FinalNewLine = lines.Count == 0 || lines[^1].Ending != null };
    }

    /// <summary>将编辑后的文档按原有 BOM、逐行换行符及末尾换行状态重新编码并原子保存。</summary>
    /// <param name="path">目标文件的绝对路径。</param>
    /// <param name="doc">包含待保存原始行的文档。</param>
    /// <param name="expected">写入前必须匹配的文件版本或缺失状态。</param>
    private void SaveEdit(string path, Document doc, AtomicFile.ExpectedContent expected) {
        var text = new StringBuilder();
        for (var index = 0; index < doc.Lines.Count; index++) {
            var line = doc.Lines[index];
            text.Append(line.Text);
            if (index < doc.Lines.Count - 1 || doc.FinalNewLine) text.Append(line.Ending ?? doc.NewLine);
        }
        var encoding = doc.BomEncoding ?? _encoding;
        var bytes = encoding.GetBytes(text.ToString());
        AtomicFile.Write(path, doc.BomEncoding is null ? bytes : [.. encoding.Preamble, .. bytes], expected);
    }

    /// <summary>使用平台换行符拼接文本，按当前格式编码后原子保存，不写 BOM。</summary>
    /// <param name="path">要创建或替换的文件路径。</param>
    /// <param name="lines">已经校验的输出行。非空文件在末行后补换行。</param>
    /// <param name="expected">条件替换时要求匹配的原始内容版本，无条件覆盖时为 null。</param>
    private void Save(string path, List<string> lines, AtomicFile.ExpectedContent? expected) => AtomicFile.Write(path,
        _encoding.GetBytes(lines.Count == 0 ? string.Empty : string.Join(Environment.NewLine, lines) + Environment.NewLine), expected);

    /// <summary>拒绝会改变节标题含义的方括号、换行及首尾空白，不限制中文字符。</summary>
    /// <param name="name">未加方括号的节名；允许空字符串表示全局配置。</param>
    private static void ValidateSection(string name) {
        ArgumentNullException.ThrowIfNull(name);
        if (name != name.Trim() || name.IndexOfAny(['[', ']', '\r', '\n']) >= 0) throw new ArgumentException("无效的 INI 节名。", nameof(name));
    }

    /// <summary>确保键写出后仍会被解析为同一个键，而不是注释、节标题或多个文本行。</summary>
    /// <param name="key">不带等号且首尾无空白的键名，允许中文。</param>
    private static void ValidateKey(string key) {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        if (key != key.Trim() || key[0] is ';' or '#' or '[' || key.IndexOfAny(['=', '\r', '\n']) >= 0)
            throw new ArgumentException("无效的 INI 键名。", nameof(key));
    }

    /// <summary>校验配置项可以安全写成一行“键=值”。</summary>
    /// <param name="key">要校验并输出的键名。</param>
    /// <param name="value">非 null 的单行值；空字符串写作“键=”。</param>
    private static void ValidateEntry(string key, string value) {
        ValidateKey(key);
        ArgumentNullException.ThrowIfNull(value);
        if (value.IndexOfAny(['\r', '\n']) >= 0) throw new ArgumentException("INI 值不能跨行。", nameof(value));
    }

    /// <summary>将读写过程中的异常转换为与项目其他序列化接口一致的 Result 错误结果。</summary>
    /// <typeparam name="T">成功时返回的数据类型；无返回值的写操作使用 Unit。</typeparam>
    /// <param name="operation">要执行一次的同步读写操作。</param>
    private static Result<T, Exception> Capture<T>(Func<T> operation) where T : notnull {
        try { return Result<T, Exception>.Ok(operation()); }
        catch (Exception error) { return Result<T, Exception>.Err(error); }
    }
}