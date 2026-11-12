using Avalonia.Threading;
using Scaffold.Mvvm.Navigation;
using Scaffold.Mvvm.Navigation.Services;

namespace Scaffold.Mvvm.Region.Services;

/// <summary>记录成功导航；返回和前进不会新增记录，取消或失败不会改变当前位置。</summary>
public sealed class RegionNavigationJournal : IRegionNavigationJournal {
    private readonly RegionNavigationService _service;
    private readonly List<NavigationContext> _entries = new();
    private int _position = -1;
    private bool _replaying;
    public bool CanGoBack => !_replaying && !_service.IsNavigating && _position > 0;
    public bool CanGoForward => !_replaying && !_service.IsNavigating && _position >= 0 && _position < _entries.Count - 1;
    public NavigationContext? CurrentEntry => _position < 0 ? null : Copy(_entries[_position]);

    /// <summary>创建绑定到指定导航服务的日志。</summary>
    /// <param name="service">所属区域的导航服务，负责执行后退和前进请求。</param>
    public RegionNavigationJournal(RegionNavigationService service) => _service = service ?? throw new ArgumentNullException(nameof(service));

    /// <summary>记录成功导航的参数快照，并丢弃当前位置之后的前进历史。</summary>
    /// <param name="context">已成功完成的导航上下文；复制参数条目但不深克隆参数对象。</param>
    internal void Record(NavigationContext context) {
        if (_position + 1 < _entries.Count) { _entries.RemoveRange(_position + 1, _entries.Count - _position - 1); }
        _entries.Add(Copy(context));
        _position = _entries.Count - 1;
    }

    /// <summary>请求返回上一项。</summary>
    /// <param name="navigationCallback">接收后退结果的回调；无上一项或当前无法导航时返回失败状态。</param>
    public void GoBack(Action<NavigationResult> navigationCallback) => Navigate(_position - 1, navigationCallback);

    /// <summary>请求前进下一项。</summary>
    /// <param name="navigationCallback">接收前进结果的回调；无下一项或当前无法导航时返回失败状态。</param>
    public void GoForward(Action<NavigationResult> navigationCallback) => Navigate(_position + 1, navigationCallback);

    /// <summary>清空日志；导航尚在确认过程中时禁止清空。</summary>
    public void Clear() {
        Dispatcher.UIThread.VerifyAccess();
        if (_service.IsNavigating) { throw new InvalidOperationException("导航进行中不能清空日志。"); }
        _entries.Clear();
        _position = -1;
    }

    /// <summary>通过正常导航流程重放记录，仅在成功后提交游标。</summary>
    /// <param name="position">待重放历史记录的零基索引。</param>
    /// <param name="callback">接收本次重放结果的回调；取消或失败不改变游标。</param>
    private void Navigate(int position, Action<NavigationResult> callback) {
        Dispatcher.UIThread.VerifyAccess();
        ArgumentNullException.ThrowIfNull(callback);
        if (_replaying || _service.IsNavigating || position < 0 || position >= _entries.Count) {
            var context = CurrentEntry ?? new NavigationContext(_service, new Uri("", UriKind.Relative));
            callback(new NavigationResult(context, false));
            return;
        }
        _replaying = true;
        var entry = _entries[position];
        try {
            _service.Navigate(entry.Uri, result => {
                if (result.Result == true) { _position = position; }
                _replaying = false;
                callback(result);
            }, entry.Parameters, false);
        } catch {
            _replaying = false;
            throw;
        }
    }

    /// <summary>复制上下文，隔离调用者对字典结构的后续修改。</summary>
    /// <param name="context">包含已合并参数的源上下文。</param>
    /// <returns>保留原始 URI、独立复制参数条目的新上下文，不重复解析查询参数。</returns>
    private static NavigationContext Copy(NavigationContext context) => new(context.NavigationService, context.Uri, context.Parameters, true);
}
