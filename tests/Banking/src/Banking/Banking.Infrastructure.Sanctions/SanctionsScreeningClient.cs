using Banking.Domain.Customers;
using Banking.Domain.Shared.Customers;
using Moderato.Http;

namespace Banking.Infrastructure.Sanctions;

/// <summary>
/// The adapter: <c>POST screenings</c> with the name, answer <c>{ "isListed": bool }</c>. A screening changes nothing
/// on the other side, so it carries an <c>Idempotency-Key</c> and is retried like a GET. Failures (timeout, open
/// circuit, 5xx after the retries) throw: registration fails rather than skipping the screening.
/// </summary>
public sealed class SanctionsScreeningClient(
    HttpClient http
) : ISanctionsScreening
{
    /// <summary>
    /// The client name: <c>Moderato:Http:Clients:sanctions</c> in configuration, and in logs and metrics.
    /// </summary>
    public const string ClientName = "sanctions";

    /// <inheritdoc />
    public async Task<bool> IsListedAsync(CustomerName name, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("screenings", UriKind.Relative))
        {
            Content = JsonContent.Create(new ScreeningRequest(name.Value)),
        };
        request.WithIdempotencyKey();   // a new key, the same on every attempt
        using var response = await http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        var answer = await response.Content.ReadFromJsonAsync<ScreeningResponse>(cancellationToken)
            ?? throw new InvalidOperationException("The sanctions screening returned no answer.");
        return answer.IsListed;
    }

    private sealed record ScreeningRequest(string Name);

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Performance",
        "CA1812",
        Justification = "Created by System.Text.Json.")]
    private sealed record ScreeningResponse(bool IsListed);
}
