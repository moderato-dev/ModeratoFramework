using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Moderato.AspNetCore.Bff;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class WindowsRecheck(
    IServiceProvider services,
    TimeProvider time,
    ILogger<WindowsRecheck> logger
)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    public async Task<RecheckResult> RunAsync(ClaimsPrincipal session)
    {
        if (services.GetService<IWindowsDirectory>() is not { } directory
            || session.FindFirst(BffClaims.Subject)?.Value is not { } sid)
            return RecheckResult.NotNow;

        WindowsAccount? account;
        using var timeout = new CancellationTokenSource(Timeout);
        try
        {
            account = await directory.FindAsync(sid, session.FindFirst(BffClaims.Name)?.Value ?? "", timeout.Token);
        }
#pragma warning disable CA1031 // Whatever a directory throws, it gave no answer: that ends nobody's session.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            BffLog.DirectoryDidNotAnswer(logger, exception);
            return RecheckResult.NotNow;
        }

        if (account is not { IsEnabled: true })
        {
            BffLog.ProviderRefused(logger, account is null ? "no such account" : "the account is disabled");
            return RecheckResult.Ended;
        }

        var identity = new ClaimsIdentity("refresh", ClaimTypes.Name, ClaimTypes.GroupSid);
        identity.AddClaim(new Claim(ClaimTypes.PrimarySid, sid));
        identity.AddClaims(account.GroupSids.Select(group => new Claim(ClaimTypes.GroupSid, group)));
        return new RecheckResult(IsEnded: false, time.GetUtcNow(), new ClaimsPrincipal(identity));
    }
}
