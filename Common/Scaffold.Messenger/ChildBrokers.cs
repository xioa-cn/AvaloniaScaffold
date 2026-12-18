using MessagePipe;
using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Messenger;

// 开放泛型不能直接作为共享实例注册。按子容器请求的消息类型解析父容器的 Core，
// 使订阅列表、缓冲值和 Core 的释放都由同一个 Host 管理。
internal sealed class MessengerRoot(IServiceProvider provider) {
    public T Get<T>() where T : class => provider.GetRequiredService<T>();
}

internal sealed class ChildBroker<T>(MessengerRoot root, FilterAttachedMessageHandlerFactory filters)
    : MessageBroker<T>(root.Get<MessageBrokerCore<T>>(), filters);

internal sealed class ChildAsyncBroker<T>(MessengerRoot root, FilterAttachedAsyncMessageHandlerFactory filters)
    : AsyncMessageBroker<T>(root.Get<AsyncMessageBrokerCore<T>>(), filters);

internal sealed class ChildBroker<TKey, T>(MessengerRoot root, FilterAttachedMessageHandlerFactory filters)
    : MessageBroker<TKey, T>(root.Get<MessageBrokerCore<TKey, T>>(), filters) where TKey : notnull;

internal sealed class ChildAsyncBroker<TKey, T>(MessengerRoot root, FilterAttachedAsyncMessageHandlerFactory filters)
    : AsyncMessageBroker<TKey, T>(root.Get<AsyncMessageBrokerCore<TKey, T>>(), filters) where TKey : notnull;

internal sealed class ChildSingletonBroker<T>(MessengerRoot root, FilterAttachedMessageHandlerFactory filters)
    : SingletonMessageBroker<T>(root.Get<SingletonMessageBrokerCore<T>>(), filters);

internal sealed class ChildSingletonAsyncBroker<T>(MessengerRoot root, FilterAttachedAsyncMessageHandlerFactory filters)
    : SingletonAsyncMessageBroker<T>(root.Get<SingletonAsyncMessageBrokerCore<T>>(), filters);

internal sealed class ChildSingletonBroker<TKey, T>(MessengerRoot root, FilterAttachedMessageHandlerFactory filters)
    : SingletonMessageBroker<TKey, T>(root.Get<SingletonMessageBrokerCore<TKey, T>>(), filters) where TKey : notnull;

internal sealed class ChildSingletonAsyncBroker<TKey, T>(MessengerRoot root, FilterAttachedAsyncMessageHandlerFactory filters)
    : SingletonAsyncMessageBroker<TKey, T>(root.Get<SingletonAsyncMessageBrokerCore<TKey, T>>(), filters) where TKey : notnull;

// MessagePipe 的缓冲 Broker 是密封类，使用组合复用同一个缓冲 Core。
internal sealed class ChildBufferedBroker<T>(MessengerRoot root, FilterAttachedMessageHandlerFactory filters)
    : IBufferedPublisher<T>, IBufferedSubscriber<T> {
    private readonly BufferedMessageBroker<T> _broker = new(root.Get<BufferedMessageBrokerCore<T>>(), filters);

    public void Publish(T message) => _broker.Publish(message);
    public IDisposable Subscribe(IMessageHandler<T> handler, params MessageHandlerFilter<T>[] filters) =>
        _broker.Subscribe(handler, filters);
}

internal sealed class ChildBufferedAsyncBroker<T>(MessengerRoot root, FilterAttachedAsyncMessageHandlerFactory filters)
    : IBufferedAsyncPublisher<T>, IBufferedAsyncSubscriber<T> {
    private readonly BufferedAsyncMessageBroker<T> _broker = new(root.Get<BufferedAsyncMessageBrokerCore<T>>(), filters);

    public void Publish(T message, CancellationToken cancellationToken = default) =>
        _broker.Publish(message, cancellationToken);
    public ValueTask PublishAsync(T message, CancellationToken cancellationToken = default) =>
        _broker.PublishAsync(message, cancellationToken);
    public ValueTask PublishAsync(T message, AsyncPublishStrategy publishStrategy, CancellationToken cancellationToken = default) =>
        _broker.PublishAsync(message, publishStrategy, cancellationToken);
    public ValueTask<IDisposable> SubscribeAsync(IAsyncMessageHandler<T> handler, CancellationToken cancellationToken = default) =>
        _broker.SubscribeAsync(handler, cancellationToken);
    public ValueTask<IDisposable> SubscribeAsync(IAsyncMessageHandler<T> handler, AsyncMessageHandlerFilter<T>[] filters,
        CancellationToken cancellationToken = default) => _broker.SubscribeAsync(handler, filters, cancellationToken);
}
