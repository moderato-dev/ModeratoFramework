using Microsoft.AspNetCore.Http;
using Moderato.Mail;

namespace Moderato.Modules.Identity.AccountMail;

internal static class AccountLinks
{
    public static Uri AppUrlOf(MailOptions options) => options.AppUrl
        ?? throw new InvalidOperationException("The mail module needs Moderato:Mail:AppUrl for the links.");

    // The tenant of the request stays in the link: in its path base, or as a subdomain of the app's own address. Any
    // other host is what somebody sent, never in a mail.
    public static Uri In(HttpRequest request, Uri app, string path) =>
        new(AddressOf(request, app), $"{request.PathBase}{path}");

    private static Uri AddressOf(HttpRequest request, Uri app) =>
        request.Host.Host.EndsWith("." + app.Host, StringComparison.OrdinalIgnoreCase)
            ? new UriBuilder(app) { Host = request.Host.Host }.Uri
            : app;
}
