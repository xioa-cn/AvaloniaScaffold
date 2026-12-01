using System.ComponentModel;
using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Modules.Scaffold.Docs.Views;
using Scaffold.Mvvm.Mvvm;
using Scaffold.Mvvm.Navigation;

namespace Scaffold.Modules.Scaffold.Docs.ViewModels;

[Service]
[Description("BuilderFactory：由构造函数生成 Create 工厂方法")]
[PageRouter<Control, DiDocsPage>(Target = "BuilderFactoryDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(DiDocsBuilderFactoryViewModel))]
public partial class DiDocsBuilderFactoryViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(DiDocsBuilderFactoryViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public DiDocsBuilderFactoryViewModel() { }

    public string PageTitle => "依赖注入文档";
    public string Breadcrumb => "开发文档  /  容器注册";
    public string Title => "BuilderFactory：由构造函数生成 Create 工厂方法";
    public string Summary => "[BuilderFactory] 把指定的构造函数公开为同一类型上的 Create 方法。它不注册 DI 服务，不缓存实例，也不生成逐步赋值的 Builder。看懂生成代码里的 new，就能判断该用它还是用容器。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("特性标在哪里？为什么默认用类型名调用？", "Common/Scaffold.Common.Utils/Factories/BuilderFactoryAttribute.cs 把 AttributeTargets 限定为 Constructor。标记选择的是一个构造重载，不是整个类：没标记的构造函数不会因此多出 Create。AllowMultiple = false 限制的是同一个构造函数，其他重载仍可各自标记。属性名和枚举类型名都叫 BuildFactoryLeft；不赋值等价于 Static。", """
            public enum BuildFactoryLeft {
                Static,
                NonStatic
            }

            [AttributeUsage(AttributeTargets.Constructor, AllowMultiple = false, Inherited = false)]
            public class BuilderFactoryAttribute : Attribute {
                public BuildFactoryLeft BuildFactoryLeft { get; set; } = BuildFactoryLeft.Static;
            }
            """),
        new("生成器如何从一个构造函数定位到一个文件？", "Gen/Scaffold.DiProvider.Gen/BuilderFactoryGenerator.cs 的 Initialize 使用特性的完整元数据名筛选符号，不靠类名猜测。它按构造函数的 ContainingType 分组，而不是按输入文件分组。因此仓库中的 BuildDemo 与 BuildDemo1 虽然写在同一个 .cs 文件里，却各自生成一个 .BuilderFactory.g.cs；同一类型分散在多个 partial 声明中的构造重载则归入同一个生成文件。", """
            var constructors = context.SyntaxProvider.ForAttributeWithMetadataName(Marker, static (_, _) => true,
                static (item, _) => item.TargetSymbol as IMethodSymbol).Where(static method => method != null);
            """),
        new("关键源码：为什么 private 构造函数也能用？", "Emit 重建目标类型的命名空间和 partial 声明，再在类型内部写入下面这行。生成的 Create 总是 public；mode 为 NonStatic 时只去掉 static，右侧仍是 new，而不是 return this。因为工厂属于目标类型本身，它可以调用 private 构造函数；private 限制的是直接 new，并不限制调用方通过这个公开工厂创建对象。嵌套类型的外层也要声明为 partial，生成器才能在另一份源码中重新打开它。", """
            source.Append(' ', indent).AppendLine($"public {(mode is 1 ? "" : "static ")}{unsafeModifier}{typeName} Create({signature}) => new {typeName}({arguments});");
            """),
        new("完整示例1：在同一类型上选择两个构造重载", "把下面的代码放入 Label.cs。项目需要普通引用 Scaffold.Common.Utils，并将 Scaffold.DiProvider.Gen 作为 Analyzer 引用；Scaffold.ModuleCreate 生成的新模块已带这两项。第一个构造函数指定文本和份数，适合作为创建首个对象的静态入口。第二个构造函数只收份数，并明确把文本设为“空白”；用它观察实例工厂到底会不会继承旧文本。", """
            using Scaffold.Common.Utils.Factories;

            namespace FactoryDemo;

            public partial class Label {
                public string Text { get; }
                public int Copies { get; }

                [BuilderFactory]
                private Label(string text, int copies = 1) {
                    Text = text;
                    Copies = copies;
                }

                [BuilderFactory(BuildFactoryLeft = BuildFactoryLeft.NonStatic)]
                private Label(int copies) : this("空白", copies) { }
            }
            """),
        new("完整示例2：对照生成结果，再从调用方验证", "FactoryDemo.Label.BuilderFactory.g.cs 中的两个方法等价于下方前两行（为便于阅读，省略了完整类型名和 partial 外壳，不要手写回 Label.cs）。调用代码放入 Program.cs。第二次调用需要已有实例作为接收者，但不读取它的 Text；两个结果是不同对象。若目标是复制原对象，需自己显式传入原值。", """
            // 生成结果（节选）
            // public static Label Create(string text, int copies = 1) => new Label(text, copies);
            // public Label Create(int copies) => new Label(copies);

            using FactoryDemo;

            var first = Label.Create("出库");
            var second = first.Create(3);
            System.Console.WriteLine($"{first.Text} / {first.Copies}");    // 出库 / 1
            System.Console.WriteLine($"{second.Text} / {second.Copies}"); // 空白 / 3
            System.Console.WriteLine(object.ReferenceEquals(first, second)); // False
            """),
        new("参数怎样从 Create 转交给原构造函数？", "生成器分别构造形参签名 signature 和实参列表 arguments。签名保留参数类型、名称、可空引用标记、默认值以及 params/ref/out 等修饰；实参则按原顺序传递，遇到 ref 或 out 会在调用构造函数时再次写出。可选参数只在签名中声明默认值，方法体仍把选定的值传下去。工厂不会替调用方从 IServiceProvider 补参数，也不会捕获构造函数抛出的异常。", """
            // 如果构造函数是：
            // private Ticket(ref int sequence, string? note = null)
            // 对应静态工厂的形状就是：
            // public static Ticket Create(ref int sequence, string? note = null)
            //     => new Ticket(ref sequence, note);
            """),
        new("排查：没有 Create，还是出现 SDI036？", """
            找不到 Create 且没有 SDI036：先确认特性标在所需构造函数上，再检查声明该类型的项目是否加载了生成器。仅在调用方项目引用分析器，不会为另一个已经编译的程序集补方法。静态入口用 Label.Create(...)；实例入口用 first.Create(...)。只有实例入口、又没有任何途径取得首个实例时，请另提供静态入口。

            SDI036 提示必须为 partial：检查目标类型和每一层外部类型，并移除 file 修饰。提示需要可实例化类型：不要标记静态构造函数，也不要在抽象类上要求生成返回该类新实例的工厂。

            SDI036 提示与 Create 冲突：检查目标类型本身是否叫 Create，或是否已有同名属性、字段或同签名方法。只改参数名、返回类型或 static 不能区分重载。若提示模式无效，则把强制转换得到的枚举值改为已定义的 Static 或 NonStatic。
            """)
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}