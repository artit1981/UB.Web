using System.ComponentModel.DataAnnotations;

namespace UB.Web.Models.Authentication;

public sealed class AccountLoginRequest
{
    [Required]
    public string Username { get; set; } = string.Empty;

    [Required]
    public string Password { get; set; } = string.Empty;

    public bool RememberMe { get; set; }
}