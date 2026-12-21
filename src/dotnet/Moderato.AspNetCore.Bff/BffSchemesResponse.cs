namespace Moderato.AspNetCore.Bff;

/// <summary>
/// The body of <c>GET /bff/schemes</c>: the sign-in schemes the shell's sign-in page offers, OpenID Connect first.
/// </summary>
/// <param name="Schemes">The sign-in schemes.</param>
public sealed record BffSchemesResponse(IReadOnlyList<BffSignInScheme> Schemes);

/// <summary>One sign-in scheme: sign in with <c>/bff/login?scheme=&lt;Name&gt;</c>.</summary>
/// <param name="Name">The authentication scheme name.</param>
/// <param name="DisplayName">The scheme's display name, else its name.</param>
public sealed record BffSignInScheme(string Name, string DisplayName);
