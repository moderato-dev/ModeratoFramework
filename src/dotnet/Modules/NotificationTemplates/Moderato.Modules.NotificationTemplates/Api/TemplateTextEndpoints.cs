using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Contracts;
using Moderato.Modules.NotificationTemplates.Application;
using Moderato.MultiTenancy.AspNetCore;
using Moderato.Notifications;

namespace Moderato.Modules.NotificationTemplates.Api;

internal sealed class TenantTemplateTextEndpoints : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) => TemplateTextEndpoints.Map(
        app.MapGroup("/texts"),
        scopes => scopes.Tenant,
        prefix: "",
        NotificationTemplatesPermissions.ManageTenant);
}

// Also the only endpoints of an app without tenants.
internal sealed class PlatformTemplateTextEndpoints : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) => TemplateTextEndpoints.Map(
        app.MapGroup("/platform/texts").RequirePlatformUser(),
        _ => TemplateTextScopes.Platform,
        prefix: "Platform",
        NotificationTemplatesPermissions.ManagePlatform);
}

internal static class TemplateTextEndpoints
{
    private const string OneText = "/{typeKey}/{channel}/{language}";

    public static void Map(
        IEndpointRouteBuilder app,
        Func<TemplateTextScopes, TemplateTextScope> scopeOf,
        string prefix,
        string permission)
    {
        MapReads(app, scopeOf, prefix, permission);
        MapChanges(app, scopeOf, prefix, permission);
        MapTrials(app, scopeOf, prefix, permission);
    }

    private static void MapReads(
        IEndpointRouteBuilder app,
        Func<TemplateTextScopes, TemplateTextScope> scopeOf,
        string prefix,
        string permission)
    {
        app.MapGetAndHead("",
            async ([FromServices] ReadTemplateTexts handler, [FromServices] TemplateTextScopes scopes,
                   CancellationToken ct) =>
                TypedResults.Ok(await handler.ListAsync(scopeOf(scopes), ct)))
           .WithName($"List{prefix}NotificationTexts")
           .WithSummary("Lists the notification types, each with, per channel, the languages with a changed text.")
           .RequireAuthorization(permission)
           .Produces<TemplateTextListResponse>();
        app.MapGetAndHead(OneText,
            ([FromRoute] string typeKey, [FromRoute] string channel, [FromRoute] string language,
             [FromServices] ReadTemplateTexts handler,
             [FromServices] TemplateTextScopes scopes, HttpContext context, CancellationToken ct) =>
                handler.GetAsync(scopeOf(scopes), typeKey, channel, language, ct).ToResult(
                    ok => TypedResults.Ok(ok).WithETag(ok.Version, context)))
           .WithName($"Get{prefix}NotificationText")
           .WithSummary("Reads the text in a channel and language, the original and the fields it can use.")
           .RequireAuthorization(permission)
           .Produces<TemplateTextResponse>()
           .ProducesETag()
           .ProducesProblem(StatusCodes.Status404NotFound);
        app.MapGetAndHead($"{OneText}/versions",
            ([FromRoute] string typeKey, [FromRoute] string channel, [FromRoute] string language,
             [AsParameters] PageRequest page, [FromServices] ReadTemplateTexts handler,
             [FromServices] TemplateTextScopes scopes, CancellationToken ct) =>
                handler.VersionsAsync(scopeOf(scopes), typeKey, channel, language, page, ct).ToOk())
           .WithName($"List{prefix}NotificationTextVersions")
           .WithSummary("Lists the versions of a text, newest first, with who changed it.")
           .RequireAuthorization(permission)
           .Produces<PagedResult<TemplateTextVersionItem>>()
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static void MapChanges(
        IEndpointRouteBuilder app,
        Func<TemplateTextScopes, TemplateTextScope> scopeOf,
        string prefix,
        string permission)
    {
        app.MapPut(OneText,
            ([FromRoute] string typeKey, [FromRoute] string channel, [FromRoute] string language,
             [FromBody] TemplateTextRequest request, IfMatchVersion expected,
             [FromServices] ChangeTemplateText handler, [FromServices] TemplateTextScopes scopes,
             CancellationToken ct) =>
                handler.ChangeAsync(
                        scopeOf(scopes),
                        typeKey,
                        channel,
                        language,
                        new NotificationTextOverride(request.Title, request.Body),
                        expected.Version,
                        ct)
                    .ToResult(
                        _ => TypedResults.NoContent(),
                        error => error switch
                        {
                            InvalidTemplateTextError e => AtField(e),
                            _ => Problems.From(error),
                        }))
           .WithName($"Change{prefix}NotificationText")
           .WithSummary("Changes the text in a channel and language: a new version (If-Match required).")
           .RequireAuthorization(permission)
           .RequireIfMatch()
           .Audited("audit.notification-templates.text-changed")
           .Produces(StatusCodes.Status204NoContent)
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        app.MapDelete(OneText,
            ([FromRoute] string typeKey, [FromRoute] string channel, [FromRoute] string language,
             IfMatchVersion expected, [FromServices] ChangeTemplateText handler,
             [FromServices] TemplateTextScopes scopes, CancellationToken ct) =>
                handler.ResetAsync(scopeOf(scopes), typeKey, channel, language, expected.Version, ct)
                    .ToResult(_ => TypedResults.NoContent()))
           .WithName($"Reset{prefix}NotificationText")
           .WithSummary("Stops using the changed text; its versions stay (If-Match required).")
           .RequireAuthorization(permission)
           .RequireIfMatch()
           .Audited("audit.notification-templates.text-reset")
           .Produces(StatusCodes.Status204NoContent)
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
    }

    [SuppressMessage(
        "Moderato",
        "MOD0803:Endpoint that writes is not audited",
        Justification = "The preview saves nothing.")]
    private static void MapTrials(
        IEndpointRouteBuilder app,
        Func<TemplateTextScopes, TemplateTextScope> scopeOf,
        string prefix,
        string permission)
    {
        app.MapPost($"{OneText}/preview",
            ([FromRoute] string typeKey, [FromRoute] string channel, [FromRoute] string language,
             [FromBody] TemplateTextRequest request, [FromServices] TryTemplateText handler,
             [FromServices] TemplateTextScopes scopes) =>
                handler.PreviewAsync(
                    scopeOf(scopes),
                    typeKey,
                    channel,
                    language,
                    new NotificationTextOverride(request.Title, request.Body)).ToResult(
                    text => TypedResults.Ok(new TemplatePreviewResponse { Title = text.Title, Body = text.Body }),
                    error => error switch
                    {
                        InvalidTemplateTextError e => AtField(e),
                        _ => Problems.From(error),
                    }))
           .WithName($"Preview{prefix}NotificationText")
           .WithSummary("Writes the text with sample values; saves nothing.")
           .RequireAuthorization(permission)
           .Produces<TemplatePreviewResponse>()
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static IResult AtField(InvalidTemplateTextError error) => Problems.Validation(
        error,
        error.Problem.IsInTitle ? nameof(TemplateTextRequest.Title) : nameof(TemplateTextRequest.Body));
}
