using UB.Web.Models.Authentication;

namespace UB.Web.Services.Authentication;

public interface IAuthenticationService
{
    Task<LoginUser?> ValidateLoginAsync(
        string username,
        string password);
}