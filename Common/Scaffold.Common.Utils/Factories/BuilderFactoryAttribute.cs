namespace Scaffold.Common.Utils.Factories;

public enum BuildFactoryLeft {
    Static,
    NonStatic
}

[AttributeUsage(AttributeTargets.Constructor, AllowMultiple = false, Inherited = false)]
public class BuilderFactoryAttribute : Attribute {
    public BuildFactoryLeft BuildFactoryLeft { get; set; } = BuildFactoryLeft.Static;
}

public partial class BuildDemo {
    [BuilderFactory]
    public BuildDemo() {
    }
}

public partial class BuildDemo1 {
    [BuilderFactory]
    public BuildDemo1() {
    }
}