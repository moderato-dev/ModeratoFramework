using System.Globalization;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Identity;
using Moderato.Context;
using Moderato.Files.Abstractions;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Identity.Infrastructure;
using Moderato.Results;

namespace Moderato.Modules.Identity.Application;

internal sealed class ReadOwnAccount(
    IOwnAccountStore accounts,
    IOwnPassword password,
    IAppUserStore appUsers,
    AccountPage page,
    ICurrentUser currentUser,
    IOptions<RequestLocalizationOptions> localization,
    IEnumerable<IdentityModuleFeature> features,
    [FromKeyedServices(IdentityModule.ModuleName)] IFiles? files = null
)
{
    public IReadOnlyList<string> Languages =>
        [.. (localization.Value.SupportedUICultures ?? []).Select(culture => culture.Name)];

    // The signed-in user, never an ID of the request.
    public Guid UserId => Guid.TryParse(currentUser.UserId, CultureInfo.InvariantCulture, out var id) ? id : default;

    public async Task<Result<OwnAccountResponse, UserNotFoundError>> GetAsync(CancellationToken cancellationToken)
    {
        if (await accounts.FindAsync(UserId, cancellationToken) is not { } account)
            return new UserNotFoundError(UserId);

        var avatar = files is not null && account.Profile.AvatarFileId is { } fileId
            ? await files.FindAsync(AccountPage.OwnerOf(UserId), fileId, cancellationToken)
            : null;
        return account.ToResponse(
            page,
            Languages,
            await appUsers.GetLoginsAsync(AppUserId.From(UserId), cancellationToken),
            account.HasPassword ? password.Rules : null,
            account is { HasPassword: true, IsEmailFromProvider: false } && features.Any(
                feature => feature.CanChangeEmail),
            avatar);
    }
}
