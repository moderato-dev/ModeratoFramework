using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace Moderato.MultiTenancy.Abstractions;

/// <summary>
/// Identifies a tenant: a DNS-label-like string (lowercase ASCII letters, digits and inner hyphens, 1 to 63 characters),
/// so it is safe in URLs, headers, host names and database names. Formats and parses as the raw value.
/// </summary>
public readonly partial record struct TenantId : ISpanParsable<TenantId>
{
    /// <summary>The pattern a tenant ID matches.</summary>
    public const string Pattern = "^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?$";

    private readonly string? _value;

    /// <summary>Creates a tenant ID.</summary>
    /// <param name="value">The value; must match <see cref="Pattern"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="value"/> does not match <see cref="Pattern"/>.</exception>
    public TenantId(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (!IsValid(value))
        {
            throw new ArgumentException($"'{value}' is not a valid tenant ID ({Pattern}).", nameof(value));
        }

        _value = value;
    }

    /// <summary>The raw value; empty for <see langword="default"/>.</summary>
    public string Value => _value ?? string.Empty;

    /// <inheritdoc/>
    public override string ToString() => Value;

    /// <inheritdoc/>
    public static TenantId Parse(string s, IFormatProvider? provider)
    {
        ArgumentNullException.ThrowIfNull(s);
        return Parse(s.AsSpan(), provider);
    }

    /// <inheritdoc/>
    public static TenantId Parse(ReadOnlySpan<char> s, IFormatProvider? provider) =>
        TryParse(s, provider, out var result) ? result : throw new FormatException($"'{s}' is not a valid tenant ID ({Pattern}).");

    /// <inheritdoc/>
    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out TenantId result)
    {
        result = default;
        return s is not null && TryParse(s.AsSpan(), provider, out result);
    }

    /// <inheritdoc/>
    public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out TenantId result)
    {
        if (!IsValid(s))
        {
            result = default;
            return false;
        }

        result = new TenantId(s.ToString());
        return true;
    }

    private static bool IsValid(ReadOnlySpan<char> value) => PatternRegex().IsMatch(value);

    // \z instead of $: $ also matches before a trailing newline. Pattern keeps $ for data annotations and OpenAPI.
    [GeneratedRegex(@"^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\z", RegexOptions.CultureInvariant)]
    private static partial Regex PatternRegex();
}
