using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Identity;

namespace Moderato.Modules.Identity.Infrastructure;

internal static class UserAccessEnding
{
    // After the user is blocked: the sessions ended with that change itself.
    public static async Task EndAccessAsync(this IServiceProvider services, AppUserId user, CancellationToken ct)
    {
        foreach (var access in services.GetServices<IUserAccessEnder>())
            await access.EndAsync(user, ct);
    }

    public static async Task EndAccessAfterPasswordChangeAsync(
        this IServiceProvider services,
        AppUserId user,
        CancellationToken ct)
    {
        foreach (var access in services.GetServices<IUserAccessEnder>())
            await access.EndAfterPasswordChangeAsync(user, ct);
    }
}
