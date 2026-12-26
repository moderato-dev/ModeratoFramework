using System.Text.RegularExpressions;
using Moderato.StronglyTypedValues;

namespace Moderato.MultiTenancy.Primitives;

/// <summary>The readable name of a tenant (<c>acme</c>), for people: URLs, logs, tools. A DNS label: lowercase ASCII
/// letters, digits and inner hyphens, 1 to 63 characters. It can change, so it is never a key: rows, headers and
/// messages hold the <see cref="TenantId"/>.</summary>
[ValueObject<string>]
public readonly partial record struct TenantSlug
{
    /// <summary>The pattern a slug matches.</summary>
    public const string Pattern = "^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?$";

    private static InvalidTenantSlugError? Validate(string value) =>
        PatternRegex().IsMatch(value) ? null : new InvalidTenantSlugError();

    // \z instead of $: $ also matches before a trailing newline. Pattern keeps $ for data annotations and OpenAPI.
    [GeneratedRegex(@"^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\z", RegexOptions.CultureInvariant)]
    private static partial Regex PatternRegex();
}
