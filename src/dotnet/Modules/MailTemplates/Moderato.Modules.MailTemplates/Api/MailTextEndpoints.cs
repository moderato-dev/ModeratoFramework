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
using Moderato.Mail.Abstractions;
using Moderato.Modules.MailTemplates.Application;
using Moderato.MultiTenancy.AspNetCore;

namespace Moderato.Modules.MailTemplates.Api;

internal sealed class TenantMailTextEndpoints : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) => MailTextEndpoints.Map(
        app.MapGroup("/texts"),
        scopes => scopes.Tenant,
        prefix: "",
        MailTemplatesPermissions.ManageTenant);
}

// Also the only endpoints of an app without tenants.
internal sealed class PlatformMailTextEndpoints : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) => MailTextEndpoints.Map(
        app.MapGroup("/platform/texts").RequirePlatformUser(),
        _ => MailTextScopes.Platform,
        prefix: "Platform",
        MailTemplatesPermissions.ManagePlatform);
}

internal static class MailTextEndpoints
{
    private const string OneText = "/{mailType}/{language}";

    public static void Map(
        IEndpointRouteBuilder app,
        Func<MailTextScopes, MailTextScope> scopeOf,
        string prefix,
        string permission)
    {
        MapReads(app, scopeOf, prefix, permission);
        MapChanges(app, scopeOf, prefix, permission);
        MapTrials(app, scopeOf, prefix, permission);
    }

    private static void MapReads(
        IEndpointRouteBuilder app,
        Func<MailTextScopes, MailTextScope> scopeOf,
        string prefix,
        string permission)
    {
        app.MapGetAndHead("",
            async ([FromServices] ReadMailTexts handler, [FromServices] MailTextScopes scopes, CancellationToken ct) =>
                TypedResults.Ok(await handler.ListAsync(scopeOf(scopes), ct)))
           .WithName($"List{prefix}MailTexts")
           .WithSummary("Lists the mails of the app, each with when it is sent and the languages with a changed text.")
           .RequireAuthorization(permission)
           .Produces<MailTextListResponse>();
        app.MapGetAndHead(OneText,
            ([FromRoute] string mailType, [FromRoute] string language, [FromServices] ReadMailTexts handler,
             [FromServices] MailTextScopes scopes, HttpContext context, CancellationToken ct) =>
                handler.GetAsync(scopeOf(scopes), mailType, language, ct).ToResult(
                    ok => TypedResults.Ok(ok).WithETag(ok.Version, context)))
           .WithName($"Get{prefix}MailText")
           .WithSummary("Reads the text of a mail in a language, the original and the fields it can use.")
           .RequireAuthorization(permission)
           .Produces<MailTextResponse>()
           .ProducesETag()
           .ProducesProblem(StatusCodes.Status404NotFound);
        app.MapGetAndHead($"{OneText}/versions",
            ([FromRoute] string mailType, [FromRoute] string language, [AsParameters] PageRequest page,
             [FromServices] ReadMailTexts handler, [FromServices] MailTextScopes scopes, CancellationToken ct) =>
                handler.VersionsAsync(scopeOf(scopes), mailType, language, page, ct).ToOk())
           .WithName($"List{prefix}MailTextVersions")
           .WithSummary("Lists the versions of a text, newest first, with who changed it.")
           .RequireAuthorization(permission)
           .Produces<PagedResult<MailTextVersionItem>>()
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static void MapChanges(
        IEndpointRouteBuilder app,
        Func<MailTextScopes, MailTextScope> scopeOf,
        string prefix,
        string permission)
    {
        app.MapPut(OneText,
            ([FromRoute] string mailType, [FromRoute] string language, [FromBody] MailTextRequest request,
             IfMatchVersion expected, [FromServices] ChangeMailText handler, [FromServices] MailTextScopes scopes,
             CancellationToken ct) =>
                handler.ChangeAsync(
                        scopeOf(scopes),
                        mailType,
                        language,
                        new MarkdownMailText(request.Subject, request.Body),
                        expected.Version,
                        ct)
                    .ToResult(
                        _ => TypedResults.NoContent(),
                        error => error switch
                        {
                            InvalidMailTextError e => AtField(e),
                            _ => Problems.From(error),
                        }))
           .WithName($"Change{prefix}MailText")
           .WithSummary("Changes the text of a mail in a language: a new version (If-Match required).")
           .RequireAuthorization(permission)
           .RequireIfMatch()
           .Audited("audit.mail-templates.text-changed")
           .Produces(StatusCodes.Status204NoContent)
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        app.MapDelete(OneText,
            ([FromRoute] string mailType, [FromRoute] string language, IfMatchVersion expected,
             [FromServices] ChangeMailText handler, [FromServices] MailTextScopes scopes, CancellationToken ct) =>
                handler.ResetAsync(scopeOf(scopes), mailType, language, expected.Version, ct)
                    .ToResult(_ => TypedResults.NoContent()))
           .WithName($"Reset{prefix}MailText")
           .WithSummary("Stops using the changed text; its versions stay (If-Match required).")
           .RequireAuthorization(permission)
           .RequireIfMatch()
           .Audited("audit.mail-templates.text-reset")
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
        Func<MailTextScopes, MailTextScope> scopeOf,
        string prefix,
        string permission)
    {
        app.MapPost($"{OneText}/preview",
            ([FromRoute] string mailType, [FromRoute] string language, [FromBody] MailTextRequest request,
             [FromServices] TryMailText handler, [FromServices] MailTextScopes scopes, CancellationToken ct) =>
                handler.PreviewAsync(
                    scopeOf(scopes),
                    mailType,
                    language,
                    new MarkdownMailText(request.Subject, request.Body),
                    ct).ToResult(
                    mail => TypedResults.Ok(mail.ToPreview()),
                    error => error switch
                    {
                        InvalidMailTextError e => AtField(e),
                        _ => Problems.From(error),
                    }))
           .WithName($"Preview{prefix}MailText")
           .WithSummary("Writes the mail with sample data; saves nothing.")
           .RequireAuthorization(permission)
           .Produces<MailPreviewResponse>()
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound);
        app.MapPost($"{OneText}/test-mail",
            ([FromRoute] string mailType, [FromRoute] string language, [FromBody] MailTextRequest request,
             [FromServices] TryMailText handler, [FromServices] MailTextScopes scopes, CancellationToken ct) =>
                handler.SendAsync(
                    scopeOf(scopes),
                    mailType,
                    language,
                    new MarkdownMailText(request.Subject, request.Body),
                    ct).ToNoContent(
                    error => error switch
                    {
                        InvalidMailTextError e => AtField(e),
                        _ => Problems.From(error),
                    }))
           .WithName($"Send{prefix}TestMail")
           .WithSummary("Sends the preview to the own mail address of the caller; saves nothing.")
           .RequireAuthorization(permission)
           .Audited("audit.mail-templates.test-sent")
           .Produces(StatusCodes.Status204NoContent)
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
    }

    private static IResult AtField(InvalidMailTextError error) => Problems.Validation(
        error,
        error.Problem.IsInSubject ? nameof(MailTextRequest.Subject) : nameof(MailTextRequest.Body));
}
