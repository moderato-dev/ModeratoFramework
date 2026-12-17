using Microsoft.Extensions.Logging;

namespace Moderato.AspNetCore.Bff;

internal static partial class BffLog
{
    [LoggerMessage(EventId = 1, Level = LogLevel.Warning, Message = "Windows sign-in refused: the {AuthenticationType} user has no SID (ADR-0036); the windows scheme needs a Windows host.")]
    public static partial void WindowsUserWithoutSid(ILogger logger, string? authenticationType);
}
