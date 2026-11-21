namespace Scaffold.Mvvm.Navigation;

public sealed record PageRegistration(string Container, string Target, string? ServiceKey) {
    public override string ToString() => $"{Container} / {Target}";
}
