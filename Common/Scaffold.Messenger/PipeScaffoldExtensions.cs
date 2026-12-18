using System.Diagnostics.CodeAnalysis;
using MessagePipe;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DependencyInjection.Shared;

namespace Scaffold.Messenger;

public static class PipeScaffoldExtensions {
    /// <summary>在 AddSharedService 前调用一次。父子容器共享消息，Scoped 通道和请求处理器按作用域隔离。</summary>
    /// <remarks>Native AOT 下，开放泛型服务的消息、键和请求响应类型应使用引用类型。</remarks>
    public static IServiceCollection AddMessenger(this IServiceCollection serviceCollection) {
        ArgumentNullException.ThrowIfNull(serviceCollection);
        if (serviceCollection.Any(entry => entry.ServiceType == typeof(MessengerRoot))) return serviceCollection;

        var shared = new ServiceCollection();
        shared.AddSingleton(provider => new MessengerRoot(provider));
        shared.AddSingleton(new MessagePipeOptions { EnableAutoRegistration = false });
        shared.AddSingleton<MessagePipeDiagnosticsInfo>();
        shared.AddSingleton<EventFactory>();

        var root = new ServiceCollection();
        var children = new ServiceCollection();
        AddLocalServices(root);
        AddLocalServices(children);
        AddBrokers(root, children);
        serviceCollection.ConfigureSharedServices(registry => {
            foreach (var descriptor in shared) registry.Register(descriptor);
            foreach (var descriptor in children) registry.RegisterChild(descriptor);
        });
        foreach (var descriptor in shared) serviceCollection.Add(descriptor);
        foreach (var descriptor in root) serviceCollection.Add(descriptor);
        return serviceCollection;
    }

    // 父子容器的发布和订阅接口成对登记，只有父容器创建和释放 Core。
    private static void AddBrokers(IServiceCollection root, IServiceCollection children) {
        // MessagePipe 1.8.2 的 AddMessagePipe 即使禁用扫描也可能裁掉构造函数。
        void AddBroker(Type publisher, Type subscriber,
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] Type core,
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] Type broker,
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] Type childBroker) {
            root.AddSingleton(core);
            root.AddSingleton(publisher, broker);
            root.AddSingleton(subscriber, broker);
            children.AddSingleton(publisher, childBroker);
            children.AddSingleton(subscriber, childBroker);
        }

        AddBroker(typeof(IPublisher<>), typeof(ISubscriber<>),
            typeof(MessageBrokerCore<>), typeof(MessageBroker<>), typeof(ChildBroker<>));
        AddBroker(typeof(IAsyncPublisher<>), typeof(IAsyncSubscriber<>),
            typeof(AsyncMessageBrokerCore<>), typeof(AsyncMessageBroker<>), typeof(ChildAsyncBroker<>));
        AddBroker(typeof(IPublisher<,>), typeof(ISubscriber<,>),
            typeof(MessageBrokerCore<,>), typeof(MessageBroker<,>), typeof(ChildBroker<,>));
        AddBroker(typeof(IAsyncPublisher<,>), typeof(IAsyncSubscriber<,>),
            typeof(AsyncMessageBrokerCore<,>), typeof(AsyncMessageBroker<,>), typeof(ChildAsyncBroker<,>));
        AddBroker(typeof(IBufferedPublisher<>), typeof(IBufferedSubscriber<>),
            typeof(BufferedMessageBrokerCore<>), typeof(BufferedMessageBroker<>), typeof(ChildBufferedBroker<>));
        AddBroker(typeof(IBufferedAsyncPublisher<>), typeof(IBufferedAsyncSubscriber<>),
            typeof(BufferedAsyncMessageBrokerCore<>), typeof(BufferedAsyncMessageBroker<>), typeof(ChildBufferedAsyncBroker<>));
        AddBroker(typeof(ISingletonPublisher<>), typeof(ISingletonSubscriber<>),
            typeof(SingletonMessageBrokerCore<>), typeof(SingletonMessageBroker<>), typeof(ChildSingletonBroker<>));
        AddBroker(typeof(ISingletonAsyncPublisher<>), typeof(ISingletonAsyncSubscriber<>),
            typeof(SingletonAsyncMessageBrokerCore<>), typeof(SingletonAsyncMessageBroker<>), typeof(ChildSingletonAsyncBroker<>));
        AddBroker(typeof(ISingletonPublisher<,>), typeof(ISingletonSubscriber<,>),
            typeof(SingletonMessageBrokerCore<,>), typeof(SingletonMessageBroker<,>), typeof(ChildSingletonBroker<,>));
        AddBroker(typeof(ISingletonAsyncPublisher<,>), typeof(ISingletonAsyncSubscriber<,>),
            typeof(SingletonAsyncMessageBrokerCore<,>), typeof(SingletonAsyncMessageBroker<,>), typeof(ChildSingletonAsyncBroker<,>));
    }

    // 过滤器工厂需要从当前模块解析业务过滤器，不能固定到父容器。
    private static void AddLocalServices(IServiceCollection serviceCollection) {
        serviceCollection.AddSingleton<AttributeFilterProvider<MessageHandlerFilterAttribute>>();
        serviceCollection.AddSingleton<AttributeFilterProvider<AsyncMessageHandlerFilterAttribute>>();
        serviceCollection.AddSingleton<AttributeFilterProvider<RequestHandlerFilterAttribute>>();
        serviceCollection.AddSingleton<AttributeFilterProvider<AsyncRequestHandlerFilterAttribute>>();
        serviceCollection.AddSingleton<FilterAttachedMessageHandlerFactory>();
        serviceCollection.AddSingleton<FilterAttachedAsyncMessageHandlerFactory>();
        serviceCollection.AddSingleton<FilterAttachedRequestHandlerFactory>();
        serviceCollection.AddSingleton<FilterAttachedAsyncRequestHandlerFactory>();

        serviceCollection.AddScoped(typeof(ScopedMessageBrokerCore<>));
        serviceCollection.AddScoped(typeof(IScopedPublisher<>), typeof(ScopedMessageBroker<>));
        serviceCollection.AddScoped(typeof(IScopedSubscriber<>), typeof(ScopedMessageBroker<>));
        serviceCollection.AddScoped(typeof(ScopedAsyncMessageBrokerCore<>));
        serviceCollection.AddScoped(typeof(IScopedAsyncPublisher<>), typeof(ScopedAsyncMessageBroker<>));
        serviceCollection.AddScoped(typeof(IScopedAsyncSubscriber<>), typeof(ScopedAsyncMessageBroker<>));
        serviceCollection.AddScoped(typeof(ScopedMessageBrokerCore<,>));
        serviceCollection.AddScoped(typeof(IScopedPublisher<,>), typeof(ScopedMessageBroker<,>));
        serviceCollection.AddScoped(typeof(IScopedSubscriber<,>), typeof(ScopedMessageBroker<,>));
        serviceCollection.AddScoped(typeof(ScopedAsyncMessageBrokerCore<,>));
        serviceCollection.AddScoped(typeof(IScopedAsyncPublisher<,>), typeof(ScopedAsyncMessageBroker<,>));
        serviceCollection.AddScoped(typeof(IScopedAsyncSubscriber<,>), typeof(ScopedAsyncMessageBroker<,>));

        serviceCollection.AddScoped(typeof(IRequestHandler<,>), typeof(RequestHandler<,>));
        serviceCollection.AddScoped(typeof(IAsyncRequestHandler<,>), typeof(AsyncRequestHandler<,>));
        serviceCollection.AddScoped(typeof(IRequestAllHandler<,>), typeof(RequestAllHandler<,>));
        serviceCollection.AddScoped(typeof(IAsyncRequestAllHandler<,>), typeof(AsyncRequestAllHandler<,>));
    }
}
