using System.Net;
using System.Text.Json.Nodes;

namespace Moderato.Testing.Integration;

/// <summary>
/// The provider's answer to the browser after sign-in: post <see cref="Fields"/> (<c>code</c>, <c>state</c>,
/// <c>iss</c>) to <see cref="RedirectUri"/>.
/// </summary>
/// <param name="RedirectUri">The app's callback.</param>
/// <param name="Fields">The authorization response.</param>
/// <param name="ResponseMode"><c>form_post</c> (the BFF's default) or <c>query</c>.</param>
public sealed record FakeOidcAuthorization(
    Uri RedirectUri,
    IReadOnlyDictionary<string, string> Fields,
    string ResponseMode = "form_post");

/// <summary>
/// The token endpoint's answer: 200 with the tokens, or an OAuth error (<c>invalid_grant</c>, <c>invalid_client</c>).
/// </summary>
/// <param name="Status">The HTTP status.</param>
/// <param name="Body">The JSON body.</param>
public sealed record FakeOidcTokenResponse(HttpStatusCode Status, JsonObject Body);

/// <summary>
/// A request the fake provider refuses (wrong client, no PKCE, unregistered redirect URI, unknown user); the message
/// says why.
/// </summary>
public sealed class FakeOidcException : Exception
{
    /// <summary>Creates the exception.</summary>
    public FakeOidcException()
    {
    }

    /// <summary>Creates the exception with the reason.</summary>
    /// <param name="message">Why the request is refused.</param>
    public FakeOidcException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception with the reason and the cause.</summary>
    /// <param name="message">Why the request is refused.</param>
    /// <param name="innerException">The cause.</param>
    public FakeOidcException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
