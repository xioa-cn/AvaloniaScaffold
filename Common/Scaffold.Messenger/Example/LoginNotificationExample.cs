using MessagePipe;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DependencyInjection.Extensions;
using Scaffold.DependencyInjection.Shared;

namespace Scaffold.Messenger.Example;

/// <summary>示例一：根容器的登录服务发布通知，子模块的标题栏同步更新用户名。</summary>
public static class LoginNotificationExample {
    // 真实项目中将消息类型放在双方都能引用的程序集。Native AOT 下使用引用类型作为消息。
    public sealed record UserLoggedIn(string UserName);

    public sealed class LoginService(IPublisher<UserLoggedIn> publisher) {
        public void OnLoginSucceeded(string userName) {
            // 普通 Publish 会在当前线程执行订阅回调，返回时标题栏已收到消息。
            publisher.Publish(new UserLoggedIn(userName));
        }
    }

    public sealed class HeaderViewModel : IDisposable {
        private readonly IDisposable _subscription;
        public string UserName { get; private set; } = "未登录";

        public HeaderViewModel(ISubscriber<UserLoggedIn> subscriber) {
            // 消息来自后台线程时，更新 Avalonia 控件或绑定属性前应先切换到 UI 线程。
            _subscription = subscriber.Subscribe(message => UserName = message.UserName);
        }

        // 消息核心由父容器持有。模块释放时取消订阅，避免它继续持有已关闭的 ViewModel。
        public void Dispose() => _subscription.Dispose();
    }

    /// <summary>调用 LoginNotificationExample.Run()，预期返回“张三”。</summary>
    public static string Run() {
        // 这里单独创建 Host 方便运行示例。实际应用已在 Program.cs 注册 Messenger，
        // 只需把 LoginService 和 HeaderViewModel 分别注册到根容器和对应模块。
        using var host = new ServiceCollection()
            .AddMessenger()
            .AddSingleton<LoginService>()
            .AddSharedService(new SharedServiceCollection())
            .BuildHostAndOpenChild();
        using var context = host.Services.EnterHostContext();

        var services = new ServiceCollection();
        services.AddSingleton<HeaderViewModel>();
        var module = services.BuildChildServiceProvider("Header");

        // 单例在首次解析时才创建。普通消息不会重放，先创建订阅者，再发布登录通知。
        var header = module.GetRequiredService<HeaderViewModel>();
        host.Services.GetRequiredService<LoginService>().OnLoginSucceeded("张三");
        return header.UserName;
    }
}
