using System.Net;
using System.Text;
using System.Text.Json;
using Banking.Application.Contracts.Accounts;
using Banking.Application.Contracts.Customers;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Customers;
using Moderato.Testing.Integration;

namespace Banking.IntegrationTests.Fixtures;

/// <summary>
/// The requests the tests repeat, each with a new <c>Idempotency-Key</c> where the endpoint requires one.
/// </summary>
internal static class BankingRequests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public static Task<HttpResponseMessage> PostAsync(
        this HttpClient client,
        string uri,
        object body,
        string? idempotencyKey = null) =>
        client.SendAsync(
            HttpMethod.Post,
            uri,
            body,
            request => request.WithIdempotencyKey(idempotencyKey ?? Guid.NewGuid().ToString()));

    /// <summary>Sends one request; <paramref name="configure"/> adds headers (If-Match, If-None-Match).</summary>
    public static async Task<HttpResponseMessage> SendAsync(
        this HttpClient client,
        HttpMethod method,
        string uri,
        object? body = null,
        Action<HttpRequestMessage>? configure = null)
    {
        using var request = new HttpRequestMessage(method, new Uri(uri, UriKind.Relative))
        {
            Content = body is null
            ? null
            : JsonContent.Create(body)
        };
        configure?.Invoke(request);
        return await client.SendAsync(request, Cancellation);
    }

    /// <summary>A JSON Patch document, <c>application/json-patch+json</c>.</summary>
    public static async Task<HttpResponseMessage> PatchAsync(this HttpClient client, string uri, string operations)
    {
        using var request = new HttpRequestMessage(HttpMethod.Patch, new Uri(uri, UriKind.Relative))
        {
            Content = new StringContent(operations, Encoding.UTF8, "application/json-patch+json"),
        };
        return await client.SendAsync(request, Cancellation);
    }

    public static async Task<CustomerId> RegisterCustomerAsync(
        this HttpClient client,
        string name,
        string? onlineBankingUserId = null)
    {
        using var response = await client.PostAsync(
            "/api/banking/customers",
            new RegisterCustomerRequest { Name = name, OnlineBankingUserId = onlineBankingUserId });
        await response.AssertStatusAsync(HttpStatusCode.Created);
        return new CustomerId((await response.ReadJsonAsync()).GetProperty("customerId").GetInt64());
    }

    public static async Task<AccountId> OpenAccountAsync(
        this HttpClient client,
        CustomerId customerId,
        string name = "Daily")
    {
        using var response = await client.PostAsync(
            $"/api/banking/customers/{customerId}/accounts",
            new OpenAccountRequest { Name = name });
        await response.AssertStatusAsync(HttpStatusCode.Created);
        return new AccountId((await response.ReadJsonAsync()).GetProperty("accountId").GetGuid());
    }

    public static async Task DepositAsync(this HttpClient client, AccountId accountId, decimal amount)
    {
        using var response = await client.PostAsync(
            $"/api/banking/accounts/{accountId}/deposits",
            new MoneyRequest { Amount = amount });
        await response.AssertStatusAsync(HttpStatusCode.OK);
    }

    public static async Task<JsonElement> GetJsonAsync(this HttpClient client, string uri)
    {
        // a Location is absolute
        using var response = await client.GetAsync(new Uri(uri, UriKind.RelativeOrAbsolute), Cancellation);
        await response.AssertStatusAsync(HttpStatusCode.OK);
        return await response.ReadJsonAsync();
    }

    public static async Task<JsonElement> ReadJsonAsync(this HttpResponseMessage response)
    {
        using var document = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(Cancellation),
            cancellationToken: Cancellation);
        return document.RootElement.Clone();
    }
}
