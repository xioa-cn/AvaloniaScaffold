using CommunityToolkit.Mvvm.Input;
using Scaffold.Mvvm.Mvvm;
using Scaffold.Mvvm.Navigation;

namespace Scaffold.Modules.Scaffold.Docs.ViewModels;

/// <summary>沿用 DiDocsPage 的摘要、代码复制和演示按钮，演示只操作本页创建的计划。</summary>
public abstract class TaskCenterArticle : ViewModelBase, IDocsArticle, INavigationAware {
    private IAsyncRelayCommand? _demo;
    private string _summary;

    protected TaskCenterArticle(string summary) => _summary = summary;

    public string PageTitle => "任务调度中心文档";
    public string Breadcrumb => $"开发文档  /  任务调度中心  /  {Title}";
    public abstract string Title { get; }
    public string Summary {
        get => _summary;
        private set => SetProperty(ref _summary, value);
    }
    public abstract IReadOnlyList<DocsSection> Sections { get; }

    // 每篇只有一个演示。离开页面时撤销演示计划，避免单例 ViewModel 长期占用任务 ID。
    protected IAsyncRelayCommand Demo(Func<CancellationToken, Task<string>> run) =>
        _demo = new AsyncRelayCommand(async (CancellationToken navigation) => {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(navigation);
            timeout.CancelAfter(TimeSpan.FromSeconds(15));
            Summary = "演示运行中，请稍候。";
            try {
                Summary = await run(timeout.Token);
            } catch (OperationCanceledException) when (timeout.IsCancellationRequested) {
                Summary = navigation.IsCancellationRequested ? "已离开页面，演示取消。" : "演示超时，请检查 Host 是否已启动。";
            } catch (Exception error) {
                Summary = $"演示未完成。{error.Message}";
            }
        });

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) => _demo?.Cancel();
    public void OnNavigatedTo(NavigationContext context) { }
}
