using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.Mail;

namespace Moderato.AspNetCore.Mail;

/// <summary>The one-click unsubscribe endpoint of notification mails (RFC 8058).</summary>
public static class MailUnsubscribeEndpointRouteBuilderExtensions
{
    /// <summary>Maps <c>POST</c> on <see cref="MailOptions.UnsubscribePath"/>: the button of the mail program posts
    /// here. No page, sign-in or redirect: the token in the address says who and what, and an
    /// <see cref="IMailUnsubscribeHandler"/> switches it off. Answers 200, or 400 for an unknown token.</summary>
    /// <param name="app">The endpoint routes of the host.</param>
    /// <returns>The endpoint, for more conventions.</returns>
    public static IEndpointConventionBuilder MapMailUnsubscribe(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var path = app.ServiceProvider.GetRequiredService<IOptions<MailOptions>>().Value.UnsubscribePath;
        return app.MapPost(path, UnsubscribeAsync)
            .WithName("UnsubscribeFromMail")
            .AllowAnonymous()
            .DisableAntiforgery()
            .Produces(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest);
    }

    private static async Task<IResult> UnsubscribeAsync(
        HttpContext context,
        MailUnsubscribeTokens tokens,
        IMailUnsubscribeHandler handler)
    {
        if (context.Request.Query["token"].ToString() is not { Length: > 0 } token
            || tokens.TryRead(token) is not { } unsubscription)
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Unknown unsubscribe link.");
        }

        await handler.UnsubscribeAsync(unsubscription, context.RequestAborted).ConfigureAwait(false);
        return TypedResults.Ok();
    }
}
