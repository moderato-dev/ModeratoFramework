using Microsoft.Extensions.DependencyInjection;
using Moderato.Testing.Integration.TestApp;
using Moderato.Testing.Integration.Tests.Fixtures;

namespace Moderato.Testing.Integration.Tests;

public sealed class HostingTheAppUnderTest
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_connection_string_reaches_the_app_before_Program_reads_its_configuration()
    {
        await using var app = new ModeratoWebApplicationFactory<Program>();
        app.WithConnectionString(
            TestAppSettings.ConnectionStringName,
            "Server=test-sql;Initial Catalog=moderato_test_x");
        using var client = app.CreateAnonymousClient();

        var seen = await client.GetStringAsync(new Uri("/settings/connection-string", UriKind.Relative), Cancellation);

        Assert.Equal("Server=test-sql;Initial Catalog=moderato_test_x", seen);
    }

    [Fact]
    public async Task The_app_runs_on_a_fake_clock_the_test_controls()
    {
        await using var app = new ModeratoWebApplicationFactory<Program>();
        var now = new DateTimeOffset(2026, 12, 10, 9, 30, 0, TimeSpan.Zero);
        app.Time.SetUtcNow(now);
        using var client = app.CreateAnonymousClient();

        Assert.Equal(
            now,
            await client.GetFromJsonAsync<DateTimeOffset>(new Uri("/time", UriKind.Relative), Cancellation));
    }

    [Fact]
    public async Task A_port_is_replaced_by_a_fake()
    {
        await using var app = new ModeratoWebApplicationFactory<Program>();
        app.ReplaceService<IGreeter>(new FakeGreeter("Hello from the fake"));
        using var client = app.CreateAnonymousClient();

        Assert.Equal(
            "Hello from the fake",
            await client.GetStringAsync(new Uri("/greeting", UriKind.Relative), Cancellation));
    }

    [Fact]
    public async Task Services_can_be_configured_after_the_app_registered_its_own()
    {
        await using var app = new ModeratoWebApplicationFactory<Program>();
        app.ConfigureServices(services => services.AddSingleton<IGreeter>(new FakeGreeter("Registered last")));
        using var client = app.CreateAnonymousClient();

        Assert.Equal(
            "Registered last",
            await client.GetStringAsync(new Uri("/greeting", UriKind.Relative), Cancellation));
    }

    [Fact]
    public async Task Configuration_cannot_change_once_the_app_has_started()
    {
        await using var app = new ModeratoWebApplicationFactory<Program>();
        app.StartServer();

        Assert.Throws<InvalidOperationException>(() => app.WithSetting("Key", "value"));
        Assert.Throws<InvalidOperationException>(() => app.ReplaceService<IGreeter>(new FakeGreeter("too late")));
    }

    [Fact]
    public async Task An_outbound_call_to_a_real_host_fails_at_once_naming_the_client_and_how_to_stub_it()
    {
        // A real call would fail transiently and the client's retry backoff would wait on the fake clock that nobody
        // advances.
        await using var app = new ModeratoWebApplicationFactory<Program>();
        app.StartServer();
        using var partner = app.Services.GetRequiredService<IHttpClientFactory>().CreateClient(
            TestAppSettings.PartnerClient);

        var refusal = await Assert.ThrowsAsync<InvalidOperationException>(
            () => partner.GetAsync(new Uri("status", UriKind.Relative), Cancellation));

        Assert.Contains($"'{TestAppSettings.PartnerClient}'", refusal.Message, StringComparison.Ordinal);
        Assert.Contains("https://partner.example.com", refusal.Message, StringComparison.Ordinal);
        Assert.Contains("ConfigurePrimaryHttpMessageHandler", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_outbound_client_whose_handler_the_test_replaced_reaches_the_stub()
    {
        await using var app = new ModeratoWebApplicationFactory<Program>();
        app.ConfigureServices(
            services => services.AddHttpClient(TestAppSettings.PartnerClient).ConfigurePrimaryHttpMessageHandler(
                () => new AnsweringHandler()));
        app.StartServer();
        using var partner = app.Services.GetRequiredService<IHttpClientFactory>().CreateClient(
            TestAppSettings.PartnerClient);

        using var response = await partner.GetAsync(new Uri("status", UriKind.Relative), Cancellation);

        Assert.Equal(System.Net.HttpStatusCode.Accepted, response.StatusCode);
    }

    [Fact]
    public async Task An_outbound_call_to_a_loopback_address_goes_to_the_network()
    {
        await using var app = new ModeratoWebApplicationFactory<Program>();
        app.StartServer();
        using var partner = app.Services.GetRequiredService<IHttpClientFactory>().CreateClient(
            TestAppSettings.PartnerClient);

        // Port 1 on loopback: nothing listens, so the network refuses the connection (not the fixture).
        await Assert.ThrowsAsync<HttpRequestException>(
            () => partner.GetAsync(new Uri("http://127.0.0.1:1/status"), Cancellation));
    }

    private sealed class AnsweringHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.Accepted));
    }
}
