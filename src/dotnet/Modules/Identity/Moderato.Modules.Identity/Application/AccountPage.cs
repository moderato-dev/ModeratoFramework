using Moderato.Files.Abstractions;

namespace Moderato.Modules.Identity.Application;

// What the host chose with AddAccountPage(...).
internal sealed record AccountPage(IReadOnlyList<ProfileField> Fields, bool HasAvatars)
{
    public const string UserEntityType = "user";

    public static readonly FileUpload Avatar = new("identity.avatar")
    {
        Container = "avatars",
        Folder = "avatars",
        MaxSize = 2.Megabytes,
        Types = [FileType.Png, FileType.Jpeg, FileType.Webp],
    };

    public static FileOwner OwnerOf(Guid userId) => FileOwner.Of(UserEntityType, userId);
}

internal sealed record ProfileField(
    string Key,
    string Label,
    int MaxLength,
    bool IsRequired
);
