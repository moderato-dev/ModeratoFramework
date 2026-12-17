using Moderato.AspNetCore.OpenApi;

namespace ModeratoApp.Host;

/// <summary>
/// The sign-in chosen at generation is not built yet: Development and Testing sign in through the fake provider (one warning),
/// every other environment refuses to start, so the app never runs without a working sign-in. Delete this file and its call in
/// <c>Program.cs</c> when the scheme ships.
/// </summary>
internal static partial class SignInSchemeGuard
{
#if (authWindows)
    private const string Problem =
        "Sign-in 'windows' (Windows authentication) is not built yet: the host has no Negotiate scheme " +
        "(https://github.com/moderato-dev/ModeratoFramework/issues/160). Until then, regenerate the sign-in with --auth oidc.";
#else
    private const string Problem =
        "Sign-in 'local' (local accounts) is not built yet: the host has no account store or sign-in page " +
        "(https://github.com/moderato-dev/ModeratoFramework/issues/161). Until then, regenerate the sign-in with --auth oidc.";
#endif

    /// <summary>Warns in Development and Testing; throws in every other environment, except during the build-time OpenAPI document run.</summary>
    /// <param name="app">The built host.</param>
    /// <exception cref="InvalidOperationException">The environment is not Development or Testing.</exception>
    public static void Check(WebApplication app)
    {
        if (BuildTimeDocument.IsGenerating)
            return;   // the build writes the OpenAPI document in Production: a refusal there would fail dotnet build
        if (!app.Environment.IsDevelopment() && !app.Environment.IsEnvironment("Testing"))
            throw new InvalidOperationException($"{Problem} Environment: {app.Environment.EnvironmentName}.");
        LogNotBuilt(app.Logger, Problem);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Problem} Signing in through the fake provider.")]
    private static partial void LogNotBuilt(ILogger logger, string problem);
}
