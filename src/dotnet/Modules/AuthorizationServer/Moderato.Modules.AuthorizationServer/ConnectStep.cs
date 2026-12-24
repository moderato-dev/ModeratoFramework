using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Bff;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Moderato.Modules.AuthorizationServer;

// The questions of a client that connects, on the sign-in page: which tenant, and what the application may do. The
// answers count at /connect/authorize only, which checks everything again.
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class ConnectStep(
    PendingConnections pending,
    ConsentQuestions questions,
    ConnectedUsers users
) : IReturnStep
{
    public const string ChooseTenant = "choose-tenant";
    public const string Consent = "consent";

    public async Task<SignInState?> FindAsync(HttpContext context, string returnUrl) =>
        await FindPendingAsync(context, returnUrl) is var (_, connection)
            ? await StateOfAsync(context, connection)
            : null;

    public async Task<ReturnStepResult> CompleteAsync(HttpContext context, string returnUrl, JsonElement input)
    {
        if (await FindPendingAsync(context, returnUrl) is not var (id, connection))
            return new ReturnStepResult(null);

        return connection.Consent is { } consent
            ? await AnswerAsync(context, returnUrl, id, connection, consent, Read<ConsentInput>(input))
            : await ChooseTenantAsync(context, connection, Read<TenantInput>(input));
    }

    // Consent: only for the user, in the tenant, that it was asked from.
    private async Task<(string Id, PendingConnection Connection)?> FindPendingAsync(
        HttpContext context,
        string returnUrl)
    {
        var (url, id) = PendingConnections.Split(returnUrl);
        if (id is null || await pending.FindAsync(id, url, context.RequestAborted) is not { } connection)
            return null;

        return connection.Consent switch
        {
            null => (id, connection),
            { Answer: null } consent when consent.Owner == users.OwnerOf(context.User) => (id, connection),
            _ => null,
        };
    }

    private async Task<SignInState?> StateOfAsync(HttpContext context, PendingConnection connection)
    {
        if (connection.Consent is not { } consent)
        {
            var tenants = await TenantChoice.SignedInToAsync(context);
            return new SignInState(ChooseTenant)
            {
                Data = new TenantQuestion([.. tenants.Select(tenant => new TenantOption($"{tenant.Id}", tenant.Name))]),
            };
        }

        var question = await questions.FindAsync(
            consent,
            context.User.FindFirst(Claims.Name)?.Value ?? "",
            await TenantNameAsync(context, consent.Owner.TenantId),
            TenantChoice.IsPossible(context),
            context.RequestAborted);
        return question is null ? null : new SignInState(Consent) { Data = question };
    }

    private async Task<ReturnStepResult> AnswerAsync(
        HttpContext context,
        string returnUrl,
        string id,
        PendingConnection connection,
        PendingConsent consent,
        ConsentInput? input)
    {
        var ct = context.RequestAborted;
        if (input?.IsOtherTenant == true && TenantChoice.IsPossible(context))
        {
            var choosing = connection with { Consent = null };
            await pending.WriteAsync(id, choosing, ct);
            return new ReturnStepResult(await StateOfAsync(context, choosing));
        }

        string[]? granted = input?.IsRefused == true
            ? null
            : [.. consent.Asked.Where(group => input?.Groups?.Contains(group) == true)];
        if (granted is [] && consent.Asked.Count > 0)
            return Refuse(
                AuthorizationServerProblemCodes.PermissionGroupRequired,
                "Choose at least one permission group, or refuse the application.");

        var answer = new ConsentAnswer(granted);
        await pending.WriteAsync(id, connection with { Consent = consent with { Answer = answer } }, ct);
        return new ReturnStepResult(
            new SignInState(SignInState.Done) { Url = $"{context.Request.PathBase.ToUriComponent()}{returnUrl}" });
    }

    private static async Task<ReturnStepResult> ChooseTenantAsync(
        HttpContext context,
        PendingConnection connection,
        TenantInput? input) =>
        await TenantChoice.FindAsync(context, input?.Tenant) is { } tenant
            ? new ReturnStepResult(
                new SignInState(SignInState.Done)
                {
                    Url = await TenantChoice.LoginUrlAsync(context, tenant, connection.Url),
                })
            : Refuse(AuthorizationServerProblemCodes.TenantNotFound, "The app has no such tenant.");

    private static async Task<string?> TenantNameAsync(HttpContext context, string? tenantId) =>
        TenantId.TryParse(tenantId, null, out var id)
        && context.RequestServices.GetService<ITenantCatalog>() is { } catalog
            ? (await catalog.FindAsync(id, context.RequestAborted))?.Name
            : null;

    private static ReturnStepResult Refuse(string code, string detail) =>
        new(null, TypedResults.Problem(
            detail: detail,
            statusCode: StatusCodes.Status400BadRequest,
            extensions: new Dictionary<string, object?> { ["code"] = code }));

    // Null: not the JSON of the page.
    private static T? Read<T>(JsonElement input)
        where T : class
    {
        try
        {
            return input.Deserialize<T>(JsonSerializerOptions.Web);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed record ConsentInput(
        IReadOnlyList<string>? Groups = null,
        bool IsRefused = false,
        bool IsOtherTenant = false);

    private sealed record TenantInput(string? Tenant = null);
}

// The contract of the step `choose-tenant` of @moderato-dev/account/connect.
internal sealed record TenantQuestion(IReadOnlyList<TenantOption> Tenants);

internal sealed record TenantOption(string Id, string Name);
