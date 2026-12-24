using System.Net;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Modules.AuthorizationServer.Tests;

public sealed class ReadingClientDocuments
{
    private const string Address = "https://product.example/client.json";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("93.184.215.14")]
    [InlineData("172.15.0.1")]
    [InlineData("172.32.0.1")]
    [InlineData("2606:4700::6810:84e5")]
    [InlineData("::ffff:93.184.215.14")]
    public void An_address_on_the_internet_is_public(string address) =>
        Assert.True(PublicAddresses.Contain(IPAddress.Parse(address)));

    [Theory]
    [InlineData("0.0.0.0")]
    [InlineData("10.1.2.3")]
    [InlineData("100.64.0.1")]
    [InlineData("127.0.0.1")]
    [InlineData("168.63.129.16")]
    [InlineData("169.254.169.254")]
    [InlineData("172.16.0.1")]
    [InlineData("192.168.1.1")]
    [InlineData("224.0.0.1")]
    [InlineData("255.255.255.255")]
    [InlineData("::")]
    [InlineData("::1")]
    [InlineData("::ffff:10.1.2.3")]
    [InlineData("::ffff:169.254.169.254")]
    [InlineData("64:ff9b::a9fe:a9fe")]
    [InlineData("2002:a9fe:a9fe::1")]
    [InlineData("fc00::1")]
    [InlineData("fe80::1")]
    [InlineData("ff02::1")]
    public void An_address_inside_a_network_is_never_public(string address) =>
        Assert.False(PublicAddresses.Contain(IPAddress.Parse(address)));

    [Theory]
    [InlineData("localhost")]
    [InlineData("127.0.0.1")]
    [InlineData("169.254.169.254")]
    [InlineData("[::1]")]
    public async Task The_server_never_connects_inside_its_own_network(string host)
    {
        await using var services = Services(documents: null);
        using var client = services.GetRequiredService<IHttpClientFactory>()
            .CreateClient(ClientMetadataDocuments.HttpClientName);

        var refused = await Assert.ThrowsAsync<HttpRequestException>(
            () => client.GetAsync(new Uri($"https://{host}/client.json"), Cancel));

        Assert.Contains("not on the public internet", refused.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("https://product.example/client.json", true)]
    [InlineData("http://product.example/client.json", false)]
    [InlineData("https://product.example", false)]
    [InlineData("https://product.example/", false)]
    [InlineData("https://product.example/a/../client.json", false)]
    [InlineData("https://PRODUCT.example/client.json", false)]
    [InlineData("https://product.example:443/client.json", false)]
    [InlineData("https://user@product.example/client.json", false)]
    [InlineData("https://product.example/client.json#part", false)]
    public void Only_the_normal_form_of_an_https_address_with_a_path_is_a_client_ID(string clientId, bool isAddress) =>
        Assert.Equal(isAddress, ClientMetadataDocuments.IsAddress(clientId));

    [Fact]
    public async Task A_document_with_only_an_address_to_go_back_to_is_enough()
    {
        var read = await ReadAsync(ProductDocuments.DocumentOf(Address));

        Assert.Equal([new Uri(ConnectApp.RedirectUri)], read!.Value.Metadata.RedirectUris);
    }

    [Theory]
    [InlineData("""{"client_id":"https://other.example/client.json","redirect_uris":["https://a.example/b"]}""")]
    [InlineData("""{"redirect_uris":["https://a.example/b"]}""")]
    [InlineData("""{"client_id":"ID"}""")]
    [InlineData("""{"client_id":"ID","redirect_uris":[]}""")]
    [InlineData("""{"client_id":"ID","redirect_uris":["http://a.example/b"]}""")]
    [InlineData("""{"client_id":"ID","redirect_uris":["https://a.example/b","javascript:alert(1)"]}""")]
    [InlineData("""{"client_id":"ID","redirect_uris":["https://a.example/b#part"]}""")]
    [InlineData("""{"client_id":"ID","redirect_uris":["https://a.example/b"],"client_secret":"x"}""")]
    [InlineData("""{"client_id":"ID","redirect_uris":["https://a.example/b"],"token_endpoint_auth_method":7}""")]
    [InlineData("""{"client_id":"ID","redirect_uris":["https://a.example/b"],"grant_types":["password"]}""")]
    [InlineData("[]")]
    [InlineData("<html>")]
    public async Task A_document_that_does_not_fit_is_refused(string document) =>
        Assert.Null(await ReadAsync(document.Replace("ID", Address, StringComparison.Ordinal)));

    [Fact]
    public async Task A_document_that_is_too_large_is_refused() =>
        Assert.Null(await ReadAsync(
            ProductDocuments.DocumentOf(Address) + new string(' ', ClientMetadata.MaxBytes)));

    [Fact]
    public async Task A_redirect_is_not_followed()
    {
        using var documents = new ProductDocuments();
        documents.Publish(Address, () => new HttpResponseMessage(HttpStatusCode.Found)
        {
            Headers = { Location = new Uri(ProductDocuments.Unknown) },
        });

        Assert.Null(await ReadAsync(documents));
        Assert.Equal([Address], documents.Reads);
    }

    [Theory]
    [InlineData("00:00:00", "00:15:00")]
    [InlineData("02:00:00", "02:00:00")]
    [InlineData("365.00:00:00", "1.00:00:00")]
    public async Task A_document_is_used_as_long_as_it_says_within_bounds(string maxAge, string expected)
    {
        using var documents = new ProductDocuments();
        documents.Publish(Address, ProductDocuments.DocumentOf(Address), TimeSpan.Parse(maxAge, null));

        Assert.Equal(TimeSpan.Parse(expected, null), (await ReadAsync(documents))!.Value.UseFor);
    }

    [Fact]
    public async Task The_name_has_no_invisible_characters()
    {
        var read = await ReadAsync(
            $$"""
            {
              "client_id": "{{Address}}",
              "client_name": "Cla\u202eude\n Code",
              "redirect_uris": ["https://a.example/b"]
            }
            """);

        Assert.Equal("Claude Code", read!.Value.Metadata.Name);
    }

    private static async Task<(ClientMetadata Metadata, TimeSpan UseFor)?> ReadAsync(string document)
    {
        using var documents = new ProductDocuments();
        documents.Publish(Address, document);
        return await ReadAsync(documents);
    }

    private static async Task<(ClientMetadata Metadata, TimeSpan UseFor)?> ReadAsync(ProductDocuments documents)
    {
        await using var services = Services(documents);
        return await services.GetRequiredService<ClientMetadataDocuments>().ReadAsync(Address, Cancel);
    }

    private static ServiceProvider Services(ProductDocuments? documents)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        ClientMetadataDocuments.AddHttpClient(services);
        services.AddSingleton<ClientMetadataDocuments>();
        documents?.AddTo(services);
        return services.BuildServiceProvider();
    }
}
