using Microsoft.Extensions.DependencyInjection;
using Moderato.Files.Abstractions;
using Moderato.Modules.Identity.Contracts;
using Moderato.Results;

namespace Moderato.Modules.Identity.Application;

internal sealed class ManageOwnAvatar(
    IOwnAccountStore accounts,
    ReadOwnAccount reader,
    [FromKeyedServices(IdentityModule.ModuleName)] IFiles files
)
{
    public async Task<Result<SetOwnAvatarError>> SetAsync(Guid fileId, CancellationToken cancellationToken)
    {
        if (await accounts.FindAsync(reader.UserId, cancellationToken) is not { } account)
            return (SetOwnAvatarError)new UserNotFoundError(reader.UserId);

        var owner = AccountPage.OwnerOf(reader.UserId);
        var pickedUp = await files.PickUpAsync(AccountPage.Avatar, fileId, owner, cancellationToken);
        if (pickedUp.IsFailure)
        {
            // The analyzer takes the arms of the exhaustive union switch for always true.
#pragma warning disable CA1508
            return pickedUp.Error switch
            {
                FileErrors.Unknown e => (SetOwnAvatarError)e,
                FileErrors.NotClean e => (SetOwnAvatarError)e,
            };
#pragma warning restore CA1508
        }

        if (account.Profile.AvatarFileId is { } replaced && replaced != fileId)
            files.Remove(owner, replaced);

        account.Profile.SetAvatar(fileId);
        var saved = await accounts.SaveAsync(account, account.Name, cancellationToken);
        return saved.IsFailure ? (SetOwnAvatarError)saved.Error : new Success();
    }

    public async Task<Result<RemoveOwnAvatarError>> RemoveAsync(CancellationToken cancellationToken)
    {
        if (await accounts.FindAsync(reader.UserId, cancellationToken) is not { } account)
            return (RemoveOwnAvatarError)new UserNotFoundError(reader.UserId);

        if (account.Profile.AvatarFileId is not { } fileId)
            return new Success();

        files.Remove(AccountPage.OwnerOf(reader.UserId), fileId);
        account.Profile.RemoveAvatar();
        var saved = await accounts.SaveAsync(account, account.Name, cancellationToken);
        return saved.IsFailure ? (RemoveOwnAvatarError)saved.Error : new Success();
    }

    public async Task<DeliveredFile?> DownloadAsync(CancellationToken cancellationToken) =>
        await accounts.FindAsync(reader.UserId, cancellationToken) is { Profile.AvatarFileId: { } fileId }
            ? await files.DownloadAsync(AccountPage.OwnerOf(reader.UserId), fileId, cancellationToken)
            : null;

    // Null until the thumbnail is made: the screen shows a placeholder.
    public async Task<DeliveredFile?> DownloadThumbnailAsync(CancellationToken cancellationToken) =>
        await accounts.FindAsync(reader.UserId, cancellationToken) is { Profile.AvatarFileId: { } fileId }
            ? await files.DownloadVariantAsync(
                AccountPage.OwnerOf(reader.UserId),
                fileId,
                AccountPage.ThumbnailVariant,
                cancellationToken)
            : null;
}
