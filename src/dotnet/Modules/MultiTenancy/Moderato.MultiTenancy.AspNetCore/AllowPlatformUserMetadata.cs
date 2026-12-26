namespace Moderato.MultiTenancy.AspNetCore;

internal sealed class AllowPlatformUserMetadata
{
    private AllowPlatformUserMetadata()
    {
    }

    public static AllowPlatformUserMetadata Instance { get; } = new();
}
