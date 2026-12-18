using MessagePipe;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DependencyInjection.Extensions;
using Scaffold.DependencyInjection.Shared;
using Scaffold.Messenger;

namespace ScaffoldCommon.Test;

public class MessengerTest {
    [Fact]
    public async Task RootAndModulesShareMessages() {
        var host = new ServiceCollection().AddMessenger().AddSharedService().BuildHostAndOpenChild();
        await using var lifetime = (IAsyncDisposable)host;
        using var context = host.Services.EnterHostContext();
        var first = new ServiceCollection().BuildChildServiceProvider("first");
        var second = new ServiceCollection().BuildChildServiceProvider("second");
        Assert.Same(host.Services.GetRequiredService<MessagePipeDiagnosticsInfo>(),
            first.GetRequiredService<MessagePipeDiagnosticsInfo>());

        var received = new List<string>();
        using var rootSub = host.Services.GetRequiredService<ISubscriber<string>>().Subscribe(received.Add);
        using var childSub = first.GetRequiredService<ISubscriber<string>>().Subscribe(received.Add);
        second.GetRequiredService<IPublisher<string>>().Publish("second");
        rootSub.Dispose();
        host.Services.GetRequiredService<IPublisher<string>>().Publish("root");
        Assert.Equal(["second", "second", "root"], received);

        using var keyed = second.GetRequiredService<IAsyncSubscriber<string, string>>()
            .Subscribe("topic", (message, _) => {
                received.Add(message);
                return ValueTask.CompletedTask;
            });
        await first.GetRequiredService<IAsyncPublisher<string, string>>().PublishAsync("topic", "async");
        Assert.Equal("async", received.Last());
    }

    [Fact]
    public void ChildDisposalPreservesBufferAndHostsStayIsolated() {
        using var root = new ServiceCollection().AddMessenger().AddSharedService().BuildServiceProvider();
        using var other = new ServiceCollection().AddMessenger().AddSharedService().BuildServiceProvider();
        var registry = root.GetRequiredService<SharedServiceCollection>();
        using (var child = registry.AddToChild(new ServiceCollection(), root).BuildServiceProvider()) {
            child.GetRequiredService<IBufferedPublisher<string>>().Publish("cached");
        }

        using var next = registry.AddToChild(new ServiceCollection(), root).BuildServiceProvider();
        var received = new List<string>();
        using var sub = next.GetRequiredService<IBufferedSubscriber<string>>().Subscribe(received.Add);
        other.GetRequiredService<IBufferedPublisher<string>>().Publish("another host");
        root.GetRequiredService<IBufferedPublisher<string>>().Publish("live");
        Assert.Equal(["cached", "live"], received);

        using var scoped = next.GetRequiredService<IScopedSubscriber<string>>().Subscribe(received.Add);
        root.GetRequiredService<IScopedPublisher<string>>().Publish("root scope");
        next.GetRequiredService<IScopedPublisher<string>>().Publish("local scope");
        Assert.Equal(["cached", "live", "local scope"], received);
    }
}
