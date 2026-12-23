namespace UB.Web.Models.Authentication;

public sealed class SignupRequest
{
    public string CompanyName { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    /// <summary>Also used as the login user name.</summary>
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string ConfirmPassword { get; set; } = string.Empty;
}
