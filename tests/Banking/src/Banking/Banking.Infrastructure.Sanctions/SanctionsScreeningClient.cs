using System.Net.Http.Headers;
using Banking.Application.Customers;
using Banking.Domain.Customers;
using Banking.Domain.Shared.Customers;
using Microsoft.Extensions.Options;
using Moderato.Http;
using Moderato.Settings.Abstractions;

namespace Banking.Infrastructure.Sanctions;

public sealed class SanctionsScreeningClient(
    HttpClient http,
    IOptionsSnapshot<SanctionsSettings> settings,
    ISecretReader secrets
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
        await AuthenticateAsync(request, cancellationToken);
        using var response = await http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        var answer = await response.Content.ReadFromJsonAsync<ScreeningResponse>(cancellationToken)
            ?? throw new InvalidOperationException("The sanctions screening returned no answer.");
        return answer.IsListed;
    }

    // <snippet:secret-setting-read>
    private async Task AuthenticateAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (settings.Value.ApiKey is not { } apiKey)
            return;   // not set: the call goes without a key

        // read where it is used; never kept, logged or returned
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            await secrets.ReadAsync(apiKey, cancellationToken));
    }
    // </snippet:secret-setting-read>

    private sealed record ScreeningRequest(string Name);

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Performance",
        "CA1812",
        Justification = "Created by System.Text.Json.")]
    private sealed record ScreeningResponse(bool IsListed);
}
