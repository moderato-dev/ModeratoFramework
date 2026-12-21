using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using HttpResults = Microsoft.AspNetCore.Http.Results;

namespace Moderato.Testing.Integration;

/// <summary>
/// Runs <see cref="FakeOidcProvider"/> as its own process (a devcontainer sidecar, E2E-fast): a sign-in page with a
/// button per user, the form post back to the app, and the back channel over HTTP. Only in <c>Development</c> and
/// <c>Testing</c>.
/// </summary>
public static class FakeOidcHostingExtensions
{
    private static readonly string[] Environments = ["Development", "Testing"];

    /// <summary>
    /// Adds the provider, bound from section <c>FakeOidc</c> (<see cref="FakeOidcProviderOptions"/>).
    /// </summary>
    /// <param name="builder">The provider's own host.</param>
    /// <param name="configure">Changes after binding.</param>
    /// <returns>The builder.</returns>
    /// <exception cref="InvalidOperationException">Another environment than Development or Testing.</exception>
    public static IHostApplicationBuilder AddFakeOidcProvider(
        this IHostApplicationBuilder builder,
        Action<FakeOidcProviderOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var environment = builder.Environment.EnvironmentName;
        if (!Environments.Contains(environment, StringComparer.Ordinal))
            throw new InvalidOperationException(
                "The fake OpenID Connect provider signs anyone in: it runs only in "
                + $"{string.Join(" or ", Environments)}, not in '{environment}'.");

        var options = new FakeOidcProviderOptions();
        builder.Configuration.GetSection(FakeOidcProviderOptions.SectionName).Bind(options);
        configure?.Invoke(options);
        builder.Services.AddSingleton(_ => new FakeOidcProvider(options));
        return builder;
    }

    /// <summary>
    /// Maps discovery, JWKS, authorize (GET: the sign-in page, POST: the chosen user), token and logout under the
    /// issuer's path.
    /// </summary>
    /// <param name="endpoints">The provider's own app.</param>
    /// <returns>The endpoints.</returns>
    public static IEndpointRouteBuilder MapFakeOidcProvider(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        var provider = endpoints.ServiceProvider.GetRequiredService<FakeOidcProvider>();
        var root = new Uri(provider.Issuer).AbsolutePath.TrimEnd('/');

        endpoints.MapGet(root + "/.well-known/openid-configuration", () => JsonResult(provider.Discovery()));
        endpoints.MapGet(root + "/jwks", () => JsonResult(provider.Jwks()));
        endpoints.MapGet(root + "/authorize", (HttpRequest request) => Refusing(() =>
        {
            var parameters =
                request.Query.ToDictionary(pair => pair.Key, pair => pair.Value.ToString(), StringComparer.Ordinal);
            provider.ValidateAuthorizationRequest(parameters);
            return HttpResults.Content(SignInPage(provider, parameters), "text/html; charset=utf-8");
        }));
        endpoints.MapPost(root + "/authorize", async (HttpRequest request) =>
        {
            var form = (await request.ReadFormAsync(request.HttpContext.RequestAborted))
                .ToDictionary(pair => pair.Key, pair => pair.Value.ToString(), StringComparer.Ordinal);
            return Refusing(() =>
            {
                var userId = form.GetValueOrDefault("user") ?? "";
                var user = provider.Users.FirstOrDefault(candidate => candidate.Id == userId)
                    ?? throw new FakeOidcException($"Unknown user '{userId}'.");
                var authorization = provider.Authorize(form, user);
                return authorization.ResponseMode == "query"
                    ? HttpResults.Redirect(
                        QueryHelpers.AddQueryString(authorization.RedirectUri.ToString(), authorization.Fields!))
                    : HttpResults.Content(FormPost(authorization), "text/html; charset=utf-8");
            });
        }).DisableAntiforgery();
        endpoints.MapPost(root + "/token", async (HttpRequest request) =>
        {
            var form = (await request.ReadFormAsync(request.HttpContext.RequestAborted))
                .ToDictionary(pair => pair.Key, pair => pair.Value.ToString(), StringComparer.Ordinal);
            var token = provider.Token(form);
            return HttpResults.Text(
                FakeOidcProvider.Json(token.Body),
                "application/json",
                Encoding.UTF8,
                (int)token.Status);
        }).DisableAntiforgery();
        endpoints.MapGet(root + "/logout", (HttpRequest request) =>
            Refusing(
                () => HttpResults.Redirect(
                    provider.EndSession(new Uri(provider.EndSessionEndpoint + request.QueryString.Value)).ToString())));
        return endpoints;
    }

    private static IResult JsonResult(System.Text.Json.Nodes.JsonObject body) =>
        HttpResults.Text(FakeOidcProvider.Json(body), "application/json", Encoding.UTF8);

    private static IResult Refusing(Func<IResult> handle)
    {
        try
        {
            return handle();
        }
        catch (FakeOidcException exception)
        {
            return HttpResults.Text(exception.Message, "text/plain", Encoding.UTF8, StatusCodes.Status400BadRequest);
        }
    }

    // One button per user; the authorize parameters travel along as hidden fields.
    private static string SignInPage(FakeOidcProvider provider, IReadOnlyDictionary<string, string> parameters)
    {
        var html = HtmlEncoder.Default;
        var page = new StringBuilder(
            "<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"><title>Sign in (fake)</title></head><body>")
            .Append("<main><h1>Sign in as</h1><p>Fake identity provider for development and tests: no passwords.</p>")
            .Append("<form method=\"post\" action=\"").Append(
                html.Encode(provider.AuthorizationEndpoint.AbsolutePath)).Append("\">");
        foreach (var (name, value) in parameters)
            page.Append("<input type=\"hidden\" name=\"").Append(html.Encode(name)).Append("\" value=\"").Append(
                html.Encode(value)).Append("\">");
        foreach (var user in provider.Users)
        {
            var details =
                string.Join(
                    " · ",
                    new[] { user.Tenant, string.Join(", ", user.Roles) }.Where(part => !string.IsNullOrEmpty(part)));
            page.Append("<p><button type=\"submit\" name=\"user\" value=\"").Append(html.Encode(user.Id))
                .Append("\" data-testid=\"sign-in-").Append(html.Encode(user.Id)).Append("\">").Append(
                    html.Encode(user.Name))
                .Append(" (").Append(html.Encode(user.Id)).Append(")</button> ").Append(html.Encode(details)).Append(
                    "</p>");
        }

        return page.Append("</form></main></body></html>").ToString();
    }

    // response_mode=form_post: the browser posts the code to the app's callback.
    private static string FormPost(FakeOidcAuthorization authorization)
    {
        var html = HtmlEncoder.Default;
        var page = new StringBuilder(
            "<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"><title>Signing in</title></head>")
            .Append("<body onload=\"document.forms[0].submit()\"><form method=\"post\" action=\"").Append(
                html.Encode(authorization.RedirectUri.ToString())).Append("\">");
        foreach (var (name, value) in authorization.Fields)
            page.Append("<input type=\"hidden\" name=\"").Append(html.Encode(name)).Append("\" value=\"").Append(
                html.Encode(value)).Append("\">");
        return page.Append(
            "<noscript><button type=\"submit\">Continue</button></noscript></form></body></html>").ToString();
    }
}
