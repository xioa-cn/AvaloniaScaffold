namespace Scaffold.Authorization.Utils;

public sealed record OnlineUser(int Id, string Account, string Name, int Level);

public sealed class Online {
    public static Online Shared { get; } = new();
    public OnlineUser? User { get; private set; }
    private Online() { }
    internal void SignIn(OnlineUser user) => User = user;
    public void SignOut() => User = null;
}