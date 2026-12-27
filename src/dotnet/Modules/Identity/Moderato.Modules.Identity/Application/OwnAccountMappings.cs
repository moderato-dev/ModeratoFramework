using Microsoft.AspNetCore.Identity;
using Moderato.Files.Abstractions;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity.Application;

internal static class OwnAccountMappings
{
    public static OwnAccountResponse ToResponse(
        this OwnAccount account,
        AccountPage page,
        IReadOnlyList<string> languages,
        IReadOnlyList<UserLoginInfo> logins,
        OwnPasswordRules? password,
        bool canChangeEmail,
        StoredFile? avatar)
    {
        var values = account.Profile.Fields;
        return new OwnAccountResponse
        {
            Name = account.Name,
            IsNameReadOnly = account.IsNameFromProvider,
            Email = account.Email,
            IsEmailVerified = account.IsEmailVerified,
            CanChangeEmail = canChangeEmail,
            Language = account.Profile.Language,
            Languages = languages,
            TimeZone = account.Profile.TimeZone,
            Fields =
            [
                .. page.Fields.Select(field => new OwnProfileField
                {
                    Key = field.Key,
                    Label = field.Label,
                    MaxLength = field.MaxLength,
                    IsRequired = field.IsRequired,
                    Value = values.GetValueOrDefault(field.Key),
                }),
            ],
            HasAvatars = page.HasAvatars,
            Avatar = account.Profile.AvatarFileId is { } fileId
                ? new OwnAvatar { FileId = fileId, FileName = avatar?.Name, Size = avatar?.Size }
                : null,
            Logins = [.. logins.Select(ToOwnLogin)],
            CanChangeLogins = page.CanChangeLogins,
            Password = password,
            Version = account.Profile.Version,
        };
    }

    public static UserProfileDetails ToDetails(this OwnAccount account) => new()
    {
        AppUserId = account.Profile.UserId,
        Name = account.Name,
        Email = account.Email,
        IsEmailVerified = account.IsEmailVerified,
        Language = account.Profile.Language,
        TimeZone = account.Profile.TimeZone,
        Fields = account.Profile.Fields,
    };

    // The provider of an OpenID Connect login is "<scheme>|<issuer>".
    private static OwnLogin ToOwnLogin(UserLoginInfo login)
    {
        var parts = login.LoginProvider.Split('|', 2);
        return new OwnLogin
        {
            LoginId = LoginId.Of(login.LoginProvider, login.ProviderKey),
            Scheme = parts[0],
            Issuer = parts.ElementAtOrDefault(1),
            Name = login.ProviderDisplayName,
        };
    }
}
