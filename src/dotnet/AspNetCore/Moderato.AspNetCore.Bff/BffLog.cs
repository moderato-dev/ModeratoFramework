using Microsoft.Extensions.Logging;

namespace Moderato.AspNetCore.Bff;

internal static partial class BffLog
{
    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Warning,
        Message = "Windows sign-in refused: the {AuthenticationType} user has no SID (ADR-0036); the windows scheme "
            + "needs a Windows host.")]
    public static partial void WindowsUserWithoutSid(ILogger logger, string? authenticationType);

    [LoggerMessage(EventId = 2, Level = LogLevel.Information, Message = "Local sign-in failed: {Reason}.")]
    public static partial void LocalSignInFailed(ILogger logger, string reason);

    [LoggerMessage(
        EventId = 3,
        Level = LogLevel.Warning,
        Message = "The identity provider gave no answer about a signed-in user ({Error}); the session goes on, asked "
            + "again later.")]
    public static partial void ProviderDidNotAnswer(ILogger logger, string? error, Exception? exception);

    [LoggerMessage(
        EventId = 4,
        Level = LogLevel.Warning,
        Message = "The Windows directory gave no answer about a signed-in user; the session goes on, asked "
            + "again later.")]
    public static partial void DirectoryDidNotAnswer(ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = 5,
        Level = LogLevel.Information,
        Message = "A session ended: the identity provider or directory no longer accepts the user ({Reason}).")]
    public static partial void ProviderRefused(ILogger logger, string reason);

    [LoggerMessage(
        EventId = 6,
        Level = LogLevel.Warning,
        Message = "The identity provider gave no refresh token: a blocked account or another group counts only at the "
            + "next sign-in. Allow this client offline access (scope offline_access).")]
    public static partial void NoRefreshToken(ILogger logger);

    [LoggerMessage(EventId = 7, Level = LogLevel.Warning, Message = "A back-channel logout was refused: {Problem}.")]
    public static partial void LogoutTokenRefused(ILogger logger, string problem);

    [LoggerMessage(
        EventId = 8,
        Level = LogLevel.Warning,
        Message = "The answer of the identity provider to a sign-in could not be used; the user can start again.")]
    public static partial void SignInCallbackFailed(ILogger logger, Exception? exception);
}
