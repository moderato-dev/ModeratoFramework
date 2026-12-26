using Moderato.Files.Abstractions;

namespace Moderato.Modules.Identity.Application;

// What the host chose with AddAccountPage(...).
internal sealed record AccountPage(IReadOnlyList<ProfileField> Fields, bool HasAvatars)
{
    // A feature of the module, e.g. the account mails, lets a local account change its address.
    public bool CanChangeEmail { get; init; }

    public bool CanChangeLogins { get; init; }

    public const string UserEntityType = "user";

    public static readonly FileUpload Avatar = new("identity.avatar")
    {
        Container = "avatars",
        Folder = "avatars",
        MaxSize = 2.Megabytes,
        Types = [FileType.Png, FileType.Jpeg, FileType.Webp],
        Variants = [new FileVariant(ThumbnailVariant, 96, 96)],
    };

    public const string ThumbnailVariant = "thumbnail";

    public static FileOwner OwnerOf(Guid userId) => FileOwner.Of(UserEntityType, userId);
}

internal sealed record ProfileField(
    string Key,
    string Label,
    int MaxLength,
    bool IsRequired
);
