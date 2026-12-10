using System.Diagnostics.CodeAnalysis;

namespace Moderato.Auditing.Abstractions;

/// <summary>Identifies an audit scope: a version 7 (time-ordered) <see cref="Guid"/>. Formats as <c>D</c>.</summary>
public readonly record struct AuditScopeId : IParsable<AuditScopeId>
{
    /// <summary>Wraps an existing scope ID.</summary>
    /// <param name="value">The ID; not <see cref="Guid.Empty"/>.</param>
    /// <exception cref="ArgumentException"><paramref name="value"/> is <see cref="Guid.Empty"/>.</exception>
    public AuditScopeId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("An audit scope ID is never empty.", nameof(value));
        }

        Value = value;
    }

    /// <summary>The underlying value.</summary>
    public Guid Value { get; }

    /// <summary>Creates a new, time-ordered scope ID.</summary>
    /// <param name="time">The clock.</param>
    /// <returns>The new ID.</returns>
    public static AuditScopeId New(TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        return new(Guid.CreateVersion7(time.GetUtcNow()));
    }

    /// <inheritdoc/>
    public override string ToString() => Value.ToString("D");

    /// <inheritdoc/>
    public static AuditScopeId Parse(string s, IFormatProvider? provider) =>
        TryParse(s, provider, out var result) ? result : throw new FormatException($"'{s}' is not an audit scope ID.");

    /// <inheritdoc/>
    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out AuditScopeId result)
    {
        if (Guid.TryParse(s, out var value) && value != Guid.Empty)
        {
            result = new(value);
            return true;
        }

        result = default;
        return false;
    }
}
