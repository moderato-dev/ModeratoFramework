using System.Diagnostics.CodeAnalysis;

namespace Moderato.Modules.AuthorizationServer;

// Message ends with the parameter name; Reason is the text for the user.
[SuppressMessage("Design", "CA1032", Justification = "Always carries the reason; never leaves this module.")]
internal sealed class RefusedPersonalKeyException(
    string reason,
    string parameter
) : ArgumentException(reason, parameter)
{
    public string Reason { get; } = reason;
}
