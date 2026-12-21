using Banking.Domain.Customers;
using Banking.Domain.Shared.Customers;
using Moderato.Http;

namespace Banking.Infrastructure.Sanctions;

public sealed class SanctionsScreeningClient(
    HttpClient http
) : ISanctionsScreening
{
    public const string ClientName = "sanctions";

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
