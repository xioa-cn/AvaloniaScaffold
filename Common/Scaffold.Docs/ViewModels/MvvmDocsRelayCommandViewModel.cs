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
[Description("RelayCommand 命令绑定文档")]
[PageRouter<Control, DiDocsPage>(Target = "RelayCommandDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(MvvmDocsRelayCommandViewModel))]
public partial class MvvmDocsRelayCommandViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(MvvmDocsRelayCommandViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public MvvmDocsRelayCommandViewModel() { }

    public string PageTitle => "MVVM 开发文档";
    public string Breadcrumb => "开发文档  /  命令绑定";
    public string Title => "按钮怎样调用 ViewModel：生成命令与手写命令";
    public string Summary => "按钮绑定的是命令属性，不是方法名。以模块配置编辑器为例：按钮和 Ctrl+S 都绑定 SaveCommand。命令通过 CanSave 判断现在能否保存，通过 Save 执行保存。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("先分清三件事：动作、条件、通知", "Save 是动作；CanSave 只回答此刻能不能做；SaveCommand.NotifyCanExecuteChanged() 告诉按钮重新询问条件。按钮绑定的是生成的公开命令属性，不是私有方法。void 方法生成 IRelayCommand，有一个业务参数时生成 IRelayCommand<T>；返回 Task 则对应 IAsyncRelayCommand 或 IAsyncRelayCommand<T>。"),
        new("可复制的同步示例：修改、保存、还原", "下面是独立的练习 VM：保存到内存快照，不读写真实 module.config。Save 的动作是提交当前文本；Restore 的动作是恢复上次提交的文本。编辑 Text 时用特性通知命令；保存时只改变了普通字段 saved，所以还要手动通知。",
            """
            using CommunityToolkit.Mvvm.ComponentModel;
            using CommunityToolkit.Mvvm.Input;
            using Scaffold.Mvvm.Mvvm;

            public partial class DraftViewModel : ViewModelBase {
                private string saved = "草稿";

                [ObservableProperty, NotifyCanExecuteChangedFor(nameof(SaveCommand))]
                public partial string Text { get; set; } = "草稿";

                private bool CanSave => Text != saved;

                [RelayCommand(CanExecute = nameof(CanSave))]
                private void Save() {
                    if (!CanSave) return;
                    saved = Text;
                    SaveCommand.NotifyCanExecuteChanged();
                }

                [RelayCommand]
                private void Restore() => Text = saved;

                private bool CanInsert(string? value) => !string.IsNullOrWhiteSpace(value);

                [RelayCommand(CanExecute = nameof(CanInsert))]
                private void Insert(string? value) {
                    if (CanInsert(value)) Text += value;
                }
            }
            """),
        new("接到 Avalonia 页面：按钮与快捷键共用一个命令", "将页面 DataContext 设为 DraftViewModel。初始保存按钮不可用；点“追加标题”后可用；按 Ctrl+S 后又不可用；继续编辑再点“还原”，会回到刚保存的文本。CommandParameter 在此传字面量；若改为绑定选中项，CanInsert 和 Insert 收到的都是该绑定值，类型必须匹配。",
            """
            <UserControl.KeyBindings>
                <KeyBinding Gesture="Ctrl+S" Command="{Binding SaveCommand}" />
            </UserControl.KeyBindings>
            <StackPanel>
                <TextBox Text="{Binding Text, Mode=TwoWay}" />
                <Button Content="追加标题" Command="{Binding InsertCommand}" CommandParameter="标题" />
                <Button Content="保存" Command="{Binding SaveCommand}" />
                <Button Content="还原" Command="{Binding RestoreCommand}" />
            </StackPanel>
            """, Language: "XML"),
        new("不用 [RelayCommand]：手写同一组命令", "RelayCommand 是普通类，不必使用同名特性。下面的 VM 在构造函数里创建三个命令，不需要 partial。将 DataContext 换成 ManualDraftViewModel，前面的 TextBox、按钮和 Ctrl+S 绑定均不用改。命令应只创建一次，不要在属性 getter 中每次 new。",
            """
            using CommunityToolkit.Mvvm.Input;
            using Scaffold.Mvvm.Mvvm;

            public class ManualDraftViewModel : ViewModelBase {
                private string saved = "草稿";
                private string text = "草稿";

                public IRelayCommand SaveCommand { get; }
                public IRelayCommand RestoreCommand { get; }
                public IRelayCommand<string> InsertCommand { get; }

                public ManualDraftViewModel() {
                    SaveCommand = new RelayCommand(Save, () => Text != saved);
                    RestoreCommand = new RelayCommand(() => Text = saved);
                    InsertCommand = new RelayCommand<string>(
                        value => Text += value, value => !string.IsNullOrWhiteSpace(value));
                }

                public string Text {
                    get => text;
                    set {
                        if (SetProperty(ref text, value)) SaveCommand.NotifyCanExecuteChanged();
                    }
                }

                private void Save() {
                    saved = Text;
                    SaveCommand.NotifyCanExecuteChanged();
                }
            }
            """),
        new("对照真实项目：CanSave 不只是 Dirty", "ModulePageViewModel 使用 AvaloniaEdit 的 TextDocument，不是上例的可观察 Text 属性。刚打开时原文与当前文本相同；只有具备超级用户权限且文本确实改动，才能保存。实际 Save 还会校验 XML、检测外部修改，再替换文件。按钮可用性不代替操作本身的权限和数据校验。",
            """
            private bool Dirty => _original != null && _original != Document.Text;
            private bool CanSave => Online.Shared.IsSuperuser && Dirty;

            """),
        new("状态变了，要让按钮重新判断", "CanSave 是计算属性，命令不会追踪它读取的 Document.Text。编辑器在 ConstructionInitialization 中订阅文本变化，调用 NotifyCanExecuteChanged() 让按钮重新查询 CanSave；这不会执行 Save。改回原文时 Dirty 变为 false。保存成功后，即使文本没变，基准 _original 已变，也要再次通知；重新加载和清空时同理。",
            """
            Document.TextChanged += (_, _) => {
                Status = Dirty ? LangSource.Instance.ModuleEditor_Dirty : "";
                SaveCommand.NotifyCanExecuteChanged();
            };
            """),
        new("异步命令与参数：按路径读取预览", "下面是独立示例，不是配置编辑器的保存实现。标记返回 Task 的方法会生成异步命令：ReadPreviewAsync 对应 ReadPreviewCommand，属性名没有 Async。让方法返回 Task 而非 async void，命令才能跟踪执行状态；默认执行期间不会接受下一次按钮点击。path 来自按钮的 CommandParameter。",
            """
            using CommunityToolkit.Mvvm.ComponentModel;
            using CommunityToolkit.Mvvm.Input;
            using Scaffold.Mvvm.Mvvm;

            public partial class PreviewViewModel : ViewModelBase {
                public string FilePath { get; init; } = "module.config";
                [ObservableProperty] public partial string Preview { get; set; } = "";

                [ObservableProperty] public partial string Status { get; set; } = "";

                [RelayCommand(IncludeCancelCommand = true)]
                private async Task ReadPreviewAsync(string? path, CancellationToken token) {
                    if (string.IsNullOrWhiteSpace(path)) return;
                    try {
                        Preview = await File.ReadAllTextAsync(path, token);
                        Status = "读取完成";
                    } catch (OperationCanceledException) when (token.IsCancellationRequested) {
                        Status = "已取消";
                    } catch (Exception error) when (error is IOException or UnauthorizedAccessException) {
                        Status = error.Message;
                    }
                }
            }
            """),
        new("CommandParameter 传的是绑定值", "这里传给 path 的是当前 VM 的 FilePath 属性值，不是字符串 FilePath。点击后读取文件，完成后 Preview 的属性通知会刷新文字。同步命令也可以用相同方式接收一个参数；无参的 SaveCommand 不需要 CommandParameter。",
            """
            <StackPanel>
                <Button Content="读取预览" Command="{Binding ReadPreviewCommand}"
                        CommandParameter="{Binding FilePath}" />
                <Button Content="取消读取" Command="{Binding ReadPreviewCancelCommand}" />
                <TextBlock Text="正在读取…" IsVisible="{Binding ReadPreviewCommand.IsRunning}" />
                <TextBlock Text="{Binding Preview}" />
                <TextBlock Text="{Binding Status}" />
            </StackPanel>
            """, Language: "XML"),
        new("不用特性：手写异步与取消命令", "在前面的 PreviewViewModel 中移除 ReadPreviewAsync 上的 [RelayCommand]，保留方法体并加入下列成员。AsyncRelayCommand<string> 接收带路径和 CancellationToken 的方法，CreateCancelCommand() 为同一个命令提供取消入口。原有 XAML 不用改；属性上的 [ObservableProperty] 与是否手写命令无关。",
            """
            public IAsyncRelayCommand<string> ReadPreviewCommand { get; }
            public System.Windows.Input.ICommand ReadPreviewCancelCommand { get; }

            public PreviewViewModel() {
                ReadPreviewCommand = new AsyncRelayCommand<string>(ReadPreviewAsync);
                ReadPreviewCancelCommand = ReadPreviewCommand.CreateCancelCommand();
            }
            """),
        new("异步执行：防重复、取消与失败", "默认情况下，同一个异步命令运行期间会对按钮报告不可执行。AllowConcurrentExecutions = true 才允许界面再次发起执行；像保存文件这种操作通常应保留默认值。取消不是强制终止：路径由 CommandParameter 传入，CancellationToken 由命令提供，必须继续传给实际 I/O。文件很小时读取可能先于取消完成。使用 Task 而不是 async void；捕获取消及预期的 I/O 错误并显示给用户，不要把失败显示为保存或读取成功。"),
        new("从代码验证，而不是猜按钮状态", "下面在测试或调试代码中验证同步示例。直接调用命令时，调用方应先检查 CanExecute，不要依赖按钮帮你拦截。对于异步示例，可用 await vm.ReadPreviewCommand.ExecuteAsync(vm.FilePath) 等到完成后再检查 Status。",
            """
            var draft = new DraftViewModel();
            System.Diagnostics.Debug.Assert(!draft.SaveCommand.CanExecute(null));
            draft.Text = "第二稿";
            System.Diagnostics.Debug.Assert(draft.SaveCommand.CanExecute(null));
            draft.SaveCommand.Execute(null);
            System.Diagnostics.Debug.Assert(!draft.SaveCommand.CanExecute(null));
            """),
        new("按钮没反应，按症状排查", "找不到命令：检查 VM 是 partial、DataContext 和编译绑定的 x:DataType 是否对应，以及是否误写成 Save 或 ReadPreviewAsyncCommand。按钮一直灰：检查条件和参数是否成立，再看状态变化后是否通知了对应命令。列表模板里找不到父 VM 的命令：模板默认绑定当前行，应从父控件的 DataContext 绑定命令，用 CommandParameter 传当前行。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
