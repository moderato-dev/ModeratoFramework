namespace Moderato.Auditing.Primitives;

/// <summary>The child row of an aggregate a field change is about, on the wire.</summary>
/// <param name="Id">The ID of the row within its aggregate.</param>
/// <param name="Action"><c>created</c>, <c>changed</c> or <c>deleted</c>.</param>
public sealed record AuditWireChildRow(string? Id, string Action)
{
    /// <summary>The ID of the row within its aggregate; <see langword="null"/> when left out.</summary>
    /// <example>3</example>
    public string? Id { get; init; } = Id;

    /// <summary><c>created</c>, <c>changed</c> or <c>deleted</c>.</summary>
    /// <example>changed</example>
    public string Action { get; init; } = Action;
}
