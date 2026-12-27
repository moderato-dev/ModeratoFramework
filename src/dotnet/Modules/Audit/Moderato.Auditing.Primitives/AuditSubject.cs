namespace Moderato.Auditing.Primitives;

/// <summary>What an audited fact is about.</summary>
/// <param name="EntityType">The entity type key (<c>user</c>).</param>
/// <param name="EntityId">The entity ID, as invariant text.</param>
public sealed record AuditSubject(string EntityType, string EntityId);
