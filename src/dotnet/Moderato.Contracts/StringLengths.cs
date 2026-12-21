namespace Moderato.Contracts;

/// <summary>
/// Shared maximum lengths of text, for data annotations (<c>[MaxLength(StringLengths.Name)]</c>), domain checks, the EF
/// Core mapping and the migrations. A module declares its own constant only where a length differs.
/// </summary>
public static class StringLengths
{
    /// <summary>A short code or key: a discount code, a reference.</summary>
    public const int Code = 64;

    /// <summary>A name or title.</summary>
    public const int Name = 128;

    /// <summary>An email address (RFC 5321 allows 254).</summary>
    public const int Email = 256;

    /// <summary>Free text: a description, a note, a reason.</summary>
    public const int Description = 2000;

    /// <summary>A URL.</summary>
    public const int Url = 2048;

    /// <summary>
    /// Every <see cref="string"/> property the module does not configure; set in the DbContext's
    /// <c>ConfigureConventions</c>:
    /// <c>configurationBuilder.Properties&lt;string&gt;().HaveMaxLength(StringLengths.Default)</c>.
    /// </summary>
    public const int Default = Email;
}
