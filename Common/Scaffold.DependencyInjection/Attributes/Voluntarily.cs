using System.Diagnostics.CodeAnalysis;
using Avalonia;
using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.DependencyInjection.Attributes;

public class
    Voluntarily<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)]
        T> : Lazy<T> {
    public Voluntarily(T @ref) : base(@ref) {
    }

    public Voluntarily(Func<T> valueFactory) : base(valueFactory) {
    }

    public Voluntarily(Func<T> valueFactory, LazyThreadSafetyMode mode) : base(valueFactory, mode) {
    }

    public Voluntarily(LazyThreadSafetyMode mode) : base(mode) {
    }
}

public partial class Demo1 : IAutomaticGeneration {
    [Inject] [FromContainer("Common")] [InjectKey("App")]
    private readonly Application _app;

    [FromConstructorProperty] public Application PropertyApplication { get; set; }
    [FromConstructorField] private Application _fieldApplication;

    [InjectionConstructor]
    public partial Demo1([FromKeyedServices("App")] Application propertyApplication,
        [FromKeyedServices("App1")] Application fieldApplication);

    [Inject(Lazy = true)] [FromContainer("Common")] [InjectKey("App")]
    private readonly Voluntarily<Application> _app1;

    public void ConstructionInitialization() {
    }
}