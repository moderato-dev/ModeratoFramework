using System.Text.RegularExpressions;
using Moderato.StronglyTypedValues;

namespace Moderato.MultiTenancy.Primitives;

/// <summary>
/// Identifies a tenant: a DNS-label-like string (lowercase ASCII letters, digits and inner hyphens, 1 to 63
/// characters), so it is safe in URLs, headers, host names and database names. Generated value object: <c>Create</c>
/// returns a <c>Result</c>, <c>TryParse</c> binds route values and headers, <c>From</c> is trusted (no validation,
/// storage). Formats as the raw value; <see langword="default"/> formats as empty.
/// </summary>
[ValueObject<string>]
public readonly partial record struct TenantId
{
    /// <summary>The pattern a tenant ID matches.</summary>
    public const string Pattern = "^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?$";

    private static InvalidTenantIdError? Validate(string value) =>
        PatternRegex().IsMatch(value) ? null : new InvalidTenantIdError();

    // \z instead of $: $ also matches before a trailing newline. Pattern keeps $ for data annotations and OpenAPI.
    [GeneratedRegex(@"^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\z", RegexOptions.CultureInvariant)]
    private static partial Regex PatternRegex();
}
