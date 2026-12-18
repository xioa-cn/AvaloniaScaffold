using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace Scaffold.ModuleCreate;

internal static class Program {
    private const string Usage = "用法：Scaffold.ModuleCreate <项目相对文件夹> <模块名> [模块类名] [--solution-folder <名称>]（不指定时不修改解决方案；无参数时交互输入）";
    private const string FolderOption = "--solution-folder";
    private const string DefaultFolder = "Scaffold.Module";

    private static int Main(string[] args) {
        Console.OutputEncoding = new UTF8Encoding(false);
        if (args is ["--help"] or ["-h"]) {
            ConsoleUi.Header();
            Console.WriteLine(Usage);
            return 0;
        }
        try {
            string? solutionFolder = null;
            if (args.Length == 0) {
                ConsoleUi.Header();
                var name = ConsoleUi.AskIdentifier("📦 模块名", "必填，例如 Scaffold.Docs", allowDots: true);
                var defaultFolder = Path.Combine("Project", name);
                var folder = ConsoleUi.Ask("📁 项目目录", $"回车使用 {defaultFolder}");
                var defaultType = ModuleWriter.DefaultClassName(name);
                var type = ConsoleUi.AskIdentifier("🧩 模块类名", $"回车使用 {defaultType}", defaultType);
                args = [folder.Length == 0 ? defaultFolder : folder, name, type];
                var answer = ConsoleUi.Ask("🗂️ 使用解决方案文件夹？", "y/N，回车不使用").ToLowerInvariant();
                if (answer is "y" or "yes" or "是") {
                    var input = ConsoleUi.Ask("🏷️ 分组名称", $"回车使用 {DefaultFolder}");
                    solutionFolder = string.IsNullOrEmpty(input) ? DefaultFolder : input;
                } else if (answer is not ("" or "n" or "no" or "否")) {
                    throw new ArgumentException("是否使用解决方案文件夹请输入 y 或 n。");
                }
            } else if (Array.IndexOf(args, FolderOption) is var index && index >= 0) {
                if (index != args.Length - 2 || string.IsNullOrWhiteSpace(args[^1]) || args[^1].StartsWith("--"))
                    throw new ArgumentException(Usage);
                solutionFolder = args[^1].Trim();
                args = args[..index];
            }
            if (args.Length is not (2 or 3)) throw new ArgumentException(Usage);
            var root = new DirectoryInfo(Environment.CurrentDirectory);
            while (root != null && !File.Exists(Path.Combine(root.FullName, "AvaloniaScaffold.slnx"))) root = root.Parent;
            if (root == null) throw new IOException("请在 AvaloniaScaffold 解决方案目录或其子目录中运行。");
            var project = ModuleWriter.Create(root.FullName, args[0], args[1], args.Length == 3 ? args[2] : ModuleWriter.DefaultClassName(args[1]));
            ConsoleUi.Success("项目已生成", project);
            if (solutionFolder != null) {
                var start = new ProcessStartInfo("dotnet") {
                    WorkingDirectory = root.FullName, UseShellExecute = false,
                    ArgumentList = { "sln", "AvaloniaScaffold.slnx", "add", project, FolderOption, solutionFolder, "--include-references", "false" }
                };
                using var process = Process.Start(start) ?? throw new IOException("无法启动 dotnet sln；项目文件已保留。");
                process.WaitForExit();
                if (process.ExitCode != 0) throw new IOException("未能加入解决方案；项目文件已保留，可用 dotnet sln add 重试。");
                ConsoleUi.Success("已加入解决方案分组", solutionFolder);
            }
            return 0;
        } catch (Exception error) when (error is ArgumentException or IOException or UnauthorizedAccessException or Win32Exception) {
            ConsoleUi.Error(error.Message);
            return 1;
        }
    }
}