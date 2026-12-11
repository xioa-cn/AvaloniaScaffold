using System.Text;
using System.Security.Cryptography;
using Scaffold.Common.Package.RustSharp;

namespace Scaffold.Serialization.IniExtensions;

/// <summary>按文件、节或键读写 INI 配置。文件路径、节名、键名和值均可使用中文。</summary>
/// <remarks>无 BOM 的输入按 UTF-8 解码，有 BOM 时识别对应的 Unicode 编码。局部编辑保留原 BOM 和换行；新建和整文件替换使用无 BOM 的 UTF-8。读写采用原子文件替换，但互斥量只协调使用本实现且路径名一致的写入者，不能代替跨进程事务或阻止外部程序直接改文件。</remarks>
public static class IniSerialization {
    private static readonly IniFormat Default = new();

    /// <inheritdoc cref="IniFormat.ReadIni"/>
    public static Result<Dictionary<string, Dictionary<string, string>>, Exception> ReadIni(string filePath) =>
        Default.ReadIni(filePath);

    /// <inheritdoc cref="IniFormat.ReadIniSnapshot"/>
    public static Result<IniSnapshot, Exception> ReadIniSnapshot(string filePath) => Default.ReadIniSnapshot(filePath);

    /// <summary>兼容旧名称。将完整覆盖文件，不保留注释；新代码建议使用 ReplaceIni。</summary>
    /// <param name="filePath">目标 INI 文件路径。</param>
    /// <param name="sections">要写入的节和键值；空节名表示全局配置。</param>
    /// <returns>写入成功返回 Unit；验证或文件操作失败时返回异常。</returns>
    public static Result<Unit, Exception> WriteIni(string filePath,
        IReadOnlyDictionary<string, Dictionary<string, string>> sections) => ReplaceIni(filePath, sections);

    /// <inheritdoc cref="IniFormat.ReplaceIni"/>
    public static Result<Unit, Exception> ReplaceIni(string filePath,
        IReadOnlyDictionary<string, Dictionary<string, string>> sections) => Default.ReplaceIni(filePath, sections);

    /// <inheritdoc cref="IniFormat.ReadSection"/>
    public static Result<Dictionary<string, string>, Exception> ReadSection(string filePath, string section) =>
        Default.ReadSection(filePath, section);

    /// <summary>兼容旧名称。替换整个节并删除未提供的旧键；新代码建议使用 ReplaceSection。</summary>
    /// <param name="filePath">目标 INI 文件路径。</param>
    /// <param name="section">要替换的节名；空字符串表示全局配置。</param>
    /// <param name="values">该节完整的键值集合。</param>
    /// <returns>写入成功返回 Unit；验证或文件操作失败时返回异常。</returns>
    public static Result<Unit, Exception> WriteSection(string filePath, string section,
        IReadOnlyDictionary<string, string> values) => ReplaceSection(filePath, section, values);

    /// <inheritdoc cref="IniFormat.ReplaceSection"/>
    public static Result<Unit, Exception> ReplaceSection(string filePath, string section,
        IReadOnlyDictionary<string, string> values) => Default.ReplaceSection(filePath, section, values);

    /// <inheritdoc cref="IniFormat.ReadKey"/>
    public static Result<string, Exception> ReadKey(string filePath, string section, string key) =>
        Default.ReadKey(filePath, section, key);

    /// <inheritdoc cref="IniFormat.WriteKey"/>
    public static Result<Unit, Exception> WriteKey(string filePath, string section, string key, string value) =>
        Default.WriteKey(filePath, section, key, value);
}