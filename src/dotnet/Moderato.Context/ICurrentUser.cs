namespace Moderato.Context;

/// <summary>
/// The user of the current DI scope, host-neutral: the ASP.NET Core adapter sets it from the claims, the context propagation
/// restores it for messages and jobs. Only the user ID: no names, no tokens.
/// </summary>
public interface ICurrentUser
{
    /// <summary>The user ID (e.g. the <c>oid</c> or <c>sub</c> claim), or <see langword="null"/> when anonymous or system work.</summary>
    string? UserId { get; }
}
