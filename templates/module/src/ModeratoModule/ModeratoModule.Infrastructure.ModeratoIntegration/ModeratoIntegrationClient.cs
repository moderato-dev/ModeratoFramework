namespace ModeratoModule.Infrastructure.ModeratoIntegration;

/// <summary>
/// The client of the ModeratoIntegration service. Implement the domain port of the module here, so the domain never
/// sees HTTP. The HTTP pipeline (timeouts, retries, circuit breaker, telemetry) comes from
/// <c>AddModeratoHttpClient</c>.
/// </summary>
public sealed class ModeratoIntegrationClient(
    HttpClient http
)
{
    /// <summary>
    /// The name of the client: its settings live under <c>Moderato:Http:Clients:moderato-integration</c>.
    /// </summary>
    public const string ClientName = "moderato-integration";

    /// <summary>Asks the service whether it is up.</summary>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns><see langword="true"/> when the service answers with a success status.</returns>
    public async Task<bool> IsAvailableAsync(CancellationToken cancellationToken)
    {
        using var response = await http.GetAsync(new Uri("health", UriKind.Relative), cancellationToken);
        return response.IsSuccessStatusCode;
    }
}
