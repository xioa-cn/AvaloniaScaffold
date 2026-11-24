namespace Scaffold.Authorization.Utils;

public sealed record OnlineUser(int Id, string Account, string Name, int Level) {
    public string? GradeName { get; init; }
}

public sealed class Online {
    public static Online Shared { get; } = new();
    public OnlineUser? User { get; private set; }
    public const string SuperuserAccount = "xioa";
    public bool IsSuperuser => User?.Account == SuperuserAccount;
    private Online() { }
    public event Action? UserChanged;
    internal void SignIn(OnlineUser user) { User = user; UserChanged?.Invoke(); }
    public void SignOut() { User = null; UserChanged?.Invoke(); }
}