using System.Reflection;
using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.OpenApi;

/// <summary>
/// The build-time document run: <c>dotnet build</c> (<c>Microsoft.Extensions.ApiDescription.Server</c>) starts the host
/// through <c>GetDocument.Insider</c> with a mock server to write <c>openapi/&lt;Host&gt;.json</c>. Settings only a
/// deployed host has (secrets, partner addresses, connection strings) are missing there.
/// </summary>
public static class BuildTimeDocument
{
    /// <summary>
    /// <see langword="true"/> while the build writes the document (the entry assembly is <c>GetDocument.Insider</c>, as
    /// ASP.NET Core documents). <c>AddModeratoOpenApi</c> then skips the start-up validation of options
    /// (<c>ValidateOnStart</c>); app code that does more at start than validating (reading a secret store, connecting)
    /// checks this itself.
    /// </summary>
    public static bool IsGenerating { get; } = Assembly.GetEntryAssembly()?.GetName().Name == "GetDocument.Insider";
}

/// <summary>
/// Replaces the host's start-up validation (every <c>ValidateOnStart</c>) during the build-time document run.
/// </summary>
// The host still resolves the obsolete contract when the async one is not registered: replace both.
#pragma warning disable SYSLIB0066
internal sealed class SkippedStartupValidation : IAsyncStartupValidator, IStartupValidator
#pragma warning restore SYSLIB0066
{
    // The build-time document run has no deployed settings: options are validated when the host really starts.
    public Task ValidateAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public void Validate()
    {
    }
}
