namespace Moderato.Http;

/// <summary>
/// The circuit of an outbound client is open: the service failed too often and the call was not even sent.
/// A transient failure like any <see cref="HttpRequestException"/>; the adapter decides (fallback, error to the caller,
/// retry later).
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Design",
    "CA1032:Implement standard exception constructors",
    Justification = "Only the pipeline creates it, always for a named client.")]
public sealed class OutboundCircuitOpenException : HttpRequestException
{
    /// <summary>Creates the exception.</summary>
    /// <param name="clientName">The client whose circuit is open.</param>
    /// <param name="inner">The resilience pipeline's exception.</param>
    public OutboundCircuitOpenException(string clientName, Exception? inner = null)
        : base($"The circuit of outbound client '{clientName}' is open; the call was not sent.", inner)
    {
        ClientName = clientName;
    }

    /// <summary>The client name given to <c>AddModeratoHttpClient</c>.</summary>
    public string ClientName { get; }
}
