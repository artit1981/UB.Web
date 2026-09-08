using UB.Web.Models.Authentication;

namespace UB.Web.State;

public sealed class UserState
{
    public LoginUser? CurrentUser { get; private set; }

    public bool IsAuthenticated =>
        CurrentUser?.IsAuthenticated == true;

    public void SetUser(LoginUser user)
    {
        CurrentUser = user;
    }

    public void Clear()
    {
        CurrentUser = null;
    }
}