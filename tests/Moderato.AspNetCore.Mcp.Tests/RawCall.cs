namespace Moderato.AspNetCore.Mcp.Tests;

// A call as any HTTP client sends it, without what the SDK's client adds.
internal static class RawCall
{
    public static async Task<string> SendAsync(HttpClient client, object parameters)
    {
        using var call = new HttpRequestMessage(HttpMethod.Post, new Uri("/mcp", UriKind.Relative))
        {
            Headers = { { "Accept", "application/json, text/event-stream" } },
            Content = JsonContent.Create(
                new { jsonrpc = "2.0", id = 1, method = "tools/call", @params = parameters }),
        };
        using var response = await client.SendAsync(call, TestContext.Current.CancellationToken);
        return await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }
}
