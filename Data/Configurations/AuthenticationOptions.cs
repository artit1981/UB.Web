namespace UB.Web.Configuration;

public sealed class AuthenticationOptions
{
    public const string SectionName = "Authentication";

    public string CookieName { get; set; } = "UB.Auth";

    public string LoginPath { get; set; } = "/login";

    public string AccessDeniedPath { get; set; } = "/access-denied";

    public int ExpireMinutes { get; set; } = 480;
}