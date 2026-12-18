using MessagePipe;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DependencyInjection.Extensions;
using Scaffold.DependencyInjection.Shared;

namespace Scaffold.Messenger.Example;

/// <summary>示例二：采集模块按设备编号异步发布报警，记录模块只接收指定设备的报警。</summary>
public static class DeviceAlarmExample {
    public sealed record DeviceAlarm(string Description);

    // 第一个泛型参数 string 是路由键，第二个是消息类型。两端的类型和设备编号都要匹配。
    public sealed class DeviceMonitor(IAsyncPublisher<string, DeviceAlarm> publisher) {
        public ValueTask ReportAsync(string deviceId, string description, CancellationToken cancellationToken) =>
            publisher.PublishAsync(deviceId, new DeviceAlarm(description), cancellationToken);
    }

    public sealed class AlarmRecorder(IAsyncSubscriber<string, DeviceAlarm> subscriber) {
        public IDisposable Listen(string deviceId, TextWriter output) {
            // 将发布方的取消令牌传给异步写入操作。返回订阅句柄，调用方可以随时停止监听。
            return subscriber.Subscribe(deviceId, async (alarm, token) => {
                var line = $"[{deviceId}] {alarm.Description}";
                await output.WriteLineAsync(line.AsMemory(), token);
            });
        }
    }

    /// <summary>调用 await DeviceAlarmExample.RunAsync()，预期仅返回“[PLC-01] 温度过高”。</summary>
    public static async Task<string> RunAsync(CancellationToken cancellationToken = default) {
        // 两个模块属于同一个 Host。实际应用复用启动时的 Host，子模块无需再调用 AddMessenger。
        using var host = new ServiceCollection()
            .AddMessenger()
            .AddSharedService(new SharedServiceCollection())
            .BuildHostAndOpenChild();
        using var context = host.Services.EnterHostContext();

        var acquisition = new ServiceCollection();
        acquisition.AddSingleton<DeviceMonitor>();
        var monitor = acquisition.BuildChildServiceProvider("Acquisition").GetRequiredService<DeviceMonitor>();

        var recording = new ServiceCollection();
        recording.AddSingleton<AlarmRecorder>();
        var recorder = recording.BuildChildServiceProvider("Recording").GetRequiredService<AlarmRecorder>();

        // 用内存模拟日志文件。退出方法时先取消订阅，再释放写入器。
        using var output = new StringWriter();
        using var subscription = recorder.Listen("PLC-01", output);
        await monitor.ReportAsync("PLC-02", "压力过低", cancellationToken); // 设备编号不匹配，跳过。
        await monitor.ReportAsync("PLC-01", "温度过高", cancellationToken);

        // PublishAsync 会等待异步订阅回调完成，此时可以直接读取记录。
        return output.ToString().TrimEnd();
    }
}
