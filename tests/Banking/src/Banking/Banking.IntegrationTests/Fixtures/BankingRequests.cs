using System.Net;
using System.Text;
using System.Text.Json;
using Banking.Application.Contracts.Accounts.Requests;
using Banking.Application.Contracts.Customers.Requests;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Customers;
using Moderato.Testing.Integration;

namespace Banking.IntegrationTests.Fixtures;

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

    public static Task<HttpResponseMessage> PatchAsync(this HttpClient client, string uri, string operations) =>
        client.SendAsync(
            HttpMethod.Patch,
            uri,
            new StringContent(operations, Encoding.UTF8, "application/json-patch+json"));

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
        using var response = await client.SendAsync(HttpMethod.Get, uri);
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
