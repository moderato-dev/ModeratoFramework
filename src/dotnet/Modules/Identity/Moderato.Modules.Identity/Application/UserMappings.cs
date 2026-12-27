using Moderato.Modules.Identity.Contracts.Responses;

namespace Moderato.Modules.Identity.Application;

internal static class UserMappings
{
    public static UserResponse ToResponse(this UserAccount user, bool isOwnAccount) => new()
    {
        AppUserId = user.Id,
        DisplayName = user.DisplayName,
        UserName = user.IsExternal ? null : user.UserName,
        Email = user.Email,
        IsEnabled = user.IsEnabled,
        IsOwnAccount = isOwnAccount,
        IsExternal = user.IsExternal,
        HasPassword = user.HasPassword,
        HasOneTimePassword = user.HasOneTimePassword,
        HasTwoFactor = user.HasTwoFactor,
        Logins = [.. user.Logins.Select(ToItem)],
        LastSignInAt = user.LastSignInAt,
    };

    // The provider of a login is `scheme`, or `scheme|issuer` (OpenID Connect).
    private static UserLoginItem ToItem(UserAccountLogin login)
    {
        var parts = login.Provider.Split('|', 2);
        return new UserLoginItem
        {
            LoginId = LoginId.Of(login.Provider, login.Key),
            Scheme = parts[0],
            Issuer = parts.ElementAtOrDefault(1),
            DisplayName = login.DisplayName,
        };
    }
}
