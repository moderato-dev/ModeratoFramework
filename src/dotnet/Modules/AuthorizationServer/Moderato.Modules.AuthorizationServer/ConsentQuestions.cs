using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using OpenIddict.Abstractions;

namespace Moderato.Modules.AuthorizationServer;

// What the user reads before an application connects.
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class ConsentQuestions(
    IOpenIddictApplicationManager applications,
    McpClientAccess access,
    Consents consents,
    IServiceProvider services
)
{
    // Null: the application is gone.
    public async Task<ConsentQuestion?> FindAsync(
        PendingConsent consent,
        string userName,
        string? tenant,
        bool canChooseTenant,
        CancellationToken ct)
    {
        if (await applications.FindByClientIdAsync(consent.ClientId, ct) is not { } application)
            return null;

        var client = McpClient.In(consent.ClientId, await applications.GetPropertiesAsync(application, ct));
        var redirectUri = consent.RedirectUri
            ?? (await applications.GetRedirectUrisAsync(application, ct)).FirstOrDefault();
        var last = await consents.LastChoiceAsync(application, consent.Owner, ct);
        return new ConsentQuestion(
            new ConsentApplication(
                await applications.GetDisplayNameAsync(application, ct) ?? consent.ClientId,
                ClientMetadataDocuments.IsAddress(consent.ClientId) ? HostOf(consent.ClientId) : null,
                HostOf(redirectUri),
                IsVerified: client is null || access.IsVerified(client)),
            userName,
            tenant,
            canChooseTenant,
            [.. consent.Asked.Select(group => Describe(group, last))]);
    }

    private ConsentGroup Describe(string group, LastChoice? last)
    {
        var texts = services.GetService<IStringLocalizerFactory>()?.Create(typeof(ConsentQuestions));
        return new ConsentGroup(
            group,
            TextOf($"permission-group.{group}") ?? group,
            TextOf($"permission-group.{group}.description"),
            IsSelected: last is null || !last.Asked.Contains(group) || last.Granted.Contains(group),
            IsNew: last is not null && !last.Asked.Contains(group));

        string? TextOf(string key) => texts?[key] is { ResourceNotFound: false } text ? text.Value : null;
    }

    // In plain ASCII, so a name with look-alike letters shows. A program's own scheme may have no host.
    private static string? HostOf(string? address) =>
        !Uri.TryCreate(address, UriKind.Absolute, out var uri)
            ? null
            : uri.IdnHost.Length > 0 ? uri.IdnHost : $"{uri.Scheme}:";
}

// The contract of the step `consent` of @moderato-dev/account/connect.
internal sealed record ConsentQuestion(
    ConsentApplication Application,
    string UserName,
    string? Tenant,
    bool CanChooseTenant,
    IReadOnlyList<ConsentGroup> Groups
);

// PublishedBy: the host of its metadata document, if it has one. RedirectHost: where the browser goes with the answer.
internal sealed record ConsentApplication(
    string Name,
    string? PublishedBy,
    string? RedirectHost,
    bool IsVerified
);

// As the user chose the last time. IsNew: not asked then, so it starts as at a first time.
internal sealed record ConsentGroup(
    string Name,
    string Title,
    string? Description,
    bool IsSelected,
    bool IsNew
);
