namespace Moderato.AspNetCore.MultiTenancy;

internal sealed class AllowPlatformUserMetadata
{
    private AllowPlatformUserMetadata()
    {
    }

    public static AllowPlatformUserMetadata Instance { get; } = new();
}
