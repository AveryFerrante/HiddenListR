namespace HiddenListR;

public sealed class AppSettings
{
    public ConnectionStringsSettings ConnectionStrings { get; init; } = new();

    public AuthSettings Auth { get; init; } = new();

    public sealed class ConnectionStringsSettings
    {
        public string DefaultConnection { get; init; } = "Data Source=hiddenlistr.db";
    }

    public sealed class AuthSettings
    {
        public double CookieExpirationHours { get; init; } = 24;
    }
}
