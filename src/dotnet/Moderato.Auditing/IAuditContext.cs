using Moderato.Auditing.Abstractions;

namespace Moderato.Auditing;

/// <summary>The ambient audit scope; read by the infrastructure that writes audit records.</summary>
public interface IAuditContext
{
    /// <summary>The innermost open scope of the current flow, or <see langword="null"/> outside any scope.</summary>
    IAuditScope? Current { get; }
}
