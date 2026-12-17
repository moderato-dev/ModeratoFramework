using Microsoft.Extensions.Logging;

namespace Moderato.AspNetCore.Bff;

internal static partial class BffLog
{
    [LoggerMessage(EventId = 1, Level = LogLevel.Warning, Message = "Windows sign-in refused for {Account}: the Windows user has no SID (ADR-0036), e.g. Kerberos on a host that gives none.")]
    public static partial void WindowsUserWithoutSid(ILogger logger, string? account);
}
