namespace ModeratoModule.Infrastructure.ModeratoIntegration;

public sealed class ModeratoIntegrationClient(
    HttpClient http
)
{
    public const string ClientName = "moderato-integration";

    public async Task<bool> IsAvailableAsync(CancellationToken cancellationToken)
    {
        using var response = await http.GetAsync(new Uri("health", UriKind.Relative), cancellationToken);
        return response.IsSuccessStatusCode;
    }
}
