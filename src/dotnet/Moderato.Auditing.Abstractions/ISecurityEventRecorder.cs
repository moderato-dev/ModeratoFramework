using Moderato.Auditing.Primitives;

namespace Moderato.Auditing.Abstractions;

/// <summary>Stores security events as audit records of category <see cref="AuditCategory.Security"/>. The identity
/// module implements it; without that module nobody does.</summary>
public interface ISecurityEventRecorder
{
    /// <summary>Stores the event at once, also when the request fails.</summary>
    /// <param name="securityEvent">The event.</param>
    /// <param name="cancellationToken">Cancels the save.</param>
    Task RecordAsync(SecurityEvent securityEvent, CancellationToken cancellationToken);
}
