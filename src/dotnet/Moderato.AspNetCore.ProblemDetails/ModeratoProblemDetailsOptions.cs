namespace Moderato.AspNetCore.ProblemDetails;

/// <summary>Options of <see cref="ProblemDetailsServiceCollectionExtensions.AddModeratoProblemDetails"/>.</summary>
public sealed class ModeratoProblemDetailsOptions
{
    /// <summary>
    /// Base of the error documentation: the problem <c>type</c> of a business error is this plus its code
    /// (<c>https://docs.example.com/errors/</c> → <c>https://docs.example.com/errors/accounts.max-reached</c>).
    /// <see langword="null"/>: ASP.NET Core's default link for the status.
    /// </summary>
    public Uri? ErrorTypeBaseUri { get; set; }

    /// <summary>
    /// Adds the exception (type, message, stack trace) to a 500 as the extension <c>exception</c>.
    /// <see langword="null"/> (default): only in the <c>Development</c> environment. Never enable it in production.
    /// </summary>
    public bool? IsExceptionDetailIncluded { get; set; }
}
