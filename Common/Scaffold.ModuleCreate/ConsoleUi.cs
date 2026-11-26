namespace Scaffold.ModuleCreate;

internal static class ConsoleUi {
    private static string Paint(string text, string style, bool redirected) {
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("NO_COLOR")) ||
            (redirected && Environment.GetEnvironmentVariable("FORCE_COLOR") != "1")) return text;
        return $"\u001b[{style}m{text}\u001b[0m";
    }

    private static string Accent(string text, string style) => Paint(text, style, Console.IsOutputRedirected);

    public static void Header() => Console.WriteLine(Accent("✨ Scaffold", "1;35") + "  /  模块创建向导\n");

    public static string Ask(string label, string hint) {
        Console.WriteLine(Accent(label, "1;36") + "  " + hint);
        Console.Write(Accent("  ❯ ", "36"));
        return Console.ReadLine()?.Trim() ?? throw new EndOfStreamException("输入已结束，未创建模块。");
    }

    public static string AskIdentifier(string label, string hint, string defaultValue = "", bool allowDots = false) {
        while (true) {
            var value = Ask(label, hint);
            if (value.Length == 0) value = defaultValue;
            if (ModuleWriter.IdentifierError(label, value, allowDots) is not { } reason) return value;
            Console.Error.WriteLine(Paint("⚠ 请重新输入", "1;33", Console.IsErrorRedirected) + "：" + reason);
        }
    }

    public static void Success(string label, string value) => Console.WriteLine(Accent("✅ " + label, "1;32") + "：" + value);

    public static void Error(string message) => Console.Error.WriteLine(Paint("❌ 操作失败", "1;31", Console.IsErrorRedirected) + "：" + message);
}
