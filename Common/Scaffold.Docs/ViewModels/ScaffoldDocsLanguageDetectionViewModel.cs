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
[Description("LanguageDetection 特性文档")]
[PageRouter<Control, DiDocsPage>(Target = "LanguageDetectionDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(ScaffoldDocsLanguageDetectionViewModel))]
public partial class ScaffoldDocsLanguageDetectionViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(ScaffoldDocsLanguageDetectionViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public ScaffoldDocsLanguageDetectionViewModel() { }

    public string PageTitle => "模块开发文档";
    public string Breadcrumb => "开发文档  /  模块多语言";
    public string Title => "用 [LanguageDetection] 生成多语言文本属性";
    public string Summary => "各语言用相同的 JSON 键保存译文。编译时，生成器把键变成可绑定的 C# 属性；运行时，LangManager 切换语言并通知页面刷新。以文档模块的 Title 为例：页面只绑定一次，不必判断当前是中文还是英文。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("把语言文件交给生成器", "在模块的 .csproj 中将 Scaffold.Lang.Gen 作为 Analyzer 引用，并把语言文件列为 AdditionalFiles。仅将 JSON 复制到输出目录不会参与生成。以下路径适用于本仓库 Common 目录下的模块。",
            """
            <ItemGroup>
              <ProjectReference Include="../../Gen/Scaffold.Lang.Gen/Scaffold.Lang.Gen.csproj"
                                OutputItemType="Analyzer" ReferenceOutputAssembly="false" />
              <CompilerVisibleProperty Include="MSBuildProjectDirectory" />
              <AdditionalFiles Include="Locales/*.json" />
            </ItemGroup>
            """, Language: "XML"),
        new("Locales/zh_cn.json", "文件名决定语言键，文件内容是 JSON 对象。下面是文档模块的中文标题。",
            """{ "Title": "Scaffold.Docs 模块" }""", Language: "JSON"),
        new("Locales/en_us.json", "同一个 Title 在英文文件中给出对应译文。也可以用嵌套对象分组，例如 Menu 下的 Home 会生成 Menu_Home 属性；叶子值必须是字符串。",
            """{ "Title": "Scaffold.Docs module" }""", Language: "JSON"),
        new("在模块上声明语言源", "每个项目只标记一次。Source 指向相对项目目录的语言文件夹，Generator 指定同一命名空间内生成的类名，Instance 决定是否生成静态单例。三个参数的默认值分别为 Locales、LangSource 和 true。",
            """
            using Scaffold.Mvvm.Mvvm;

            [LanguageDetection(Source = "Locales", Instance = true, Generator = "DocsModuleLang")]
            public partial class DocsModule { }
            """),
        new("绑定标题并切换语言", "DocsModule 在 OnInitialized 中访问 DocsModuleLang.Instance，使语言源登记到 LangManager 并立即应用当前语言。以下 XAML 假设 docs 映射到 DocsModuleLang 所在命名空间。绑定到 Title 属性而不是复制它当前的字符串，切换后界面才能随属性通知更新。",
            """
            <TextBlock Text="{Binding Title, Source={x:Static docs:DocsModuleLang.Instance}}" />
            """, Language: "XML"),
        new("在运行时选择语言", "语言键忽略大小写，并将连字符转为下划线，因此 en-US 对应 en_us.json。若设为 Instance = false，则没有静态 Instance；请自行 new 出语言源并保留该对象供界面绑定。缺少某个键的译文时，生成器回退到按文件路径排序后最先读到的该键文本，不保证是中文。",
            """
            await LangManager.Instance.ChangeLangAsync("en-US");
            """)
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
