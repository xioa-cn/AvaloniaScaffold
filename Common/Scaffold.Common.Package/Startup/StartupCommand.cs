namespace Scaffold.Common.Package.Startup;

public class StartupCommand(string[]? args)
{
    public string[]? Args { get; } = args;
}