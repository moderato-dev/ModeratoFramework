using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Moderato.Http.Tests;

public sealed class ConfiguringAnOutboundClient
{
    [Fact]
    public async Task The_typed_client_gets_the_configured_base_address()
    {
        await using var outbound = await Outbound.StartAsync(
            options => options.BaseAddress = new Uri("https://api.partner.example/v2/"));

        Assert.Equal(new Uri("https://api.partner.example/v2/"), outbound.Client.Http.BaseAddress);
    }

    [Fact]
    public async Task Settings_are_bound_from_the_clients_configuration_section()
    {
        await using var outbound = await Outbound.StartAsync(
            options => options.BaseAddress = null,
            configuration: new()
            {
                ["Moderato:Http:Clients:payments:BaseAddress"] = "https://configured.example/",
                ["Moderato:Http:Clients:payments:MaxRetryAttempts"] = "1",
            });

        var options = outbound.Services.GetRequiredService<IOptionsMonitor<ModeratoHttpClientOptions>>().Get(
            Outbound.ClientName);
        Assert.Equal(new Uri("https://configured.example/"), options.BaseAddress);
        Assert.Equal(1, options.MaxRetryAttempts);
    }

    [Fact]
    public async Task A_missing_base_address_stops_the_host_at_start()
    {
        var failure = await Outbound.StartFailingAsync(options => options.BaseAddress = null);

        Assert.Contains("BaseAddress", failure, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Plain_http_is_refused_outside_Development()
    {
        var failure = await Outbound.StartFailingAsync(
            options => options.BaseAddress = new Uri("http://payments.internal/"),
            environment: "Production");

        Assert.Contains("https", failure, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Plain_http_is_allowed_in_Development_for_local_stand_ins()
    {
        await using var outbound = await Outbound.StartAsync(
            options => options.BaseAddress = new Uri("http://localhost:5099/"));

        Assert.Equal("http", outbound.Client.Http.BaseAddress?.Scheme);
    }

    [Fact]
    public async Task Credentials_in_the_base_address_are_refused()
    {
        var failure = await Outbound.StartFailingAsync(
            options => options.BaseAddress = new Uri("https://user:secret@payments.example/"));

        Assert.DoesNotContain("secret", failure, StringComparison.Ordinal);
        Assert.Contains("credentials", failure, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_attempt_timeout_that_is_not_shorter_than_the_total_timeout_is_refused()
    {
        var failure = await Outbound.StartFailingAsync(options =>
            {
                options.TotalTimeout = TimeSpan.FromSeconds(5);
                options.AttemptTimeout = TimeSpan.FromSeconds(5);
            });

        Assert.Contains("AttemptTimeout", failure, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Out_of_range_values_are_refused_by_their_data_annotations()
    {
        var failure = await Outbound.StartFailingAsync(options => options.MaxRetryAttempts = 50);

        Assert.Contains("MaxRetryAttempts", failure, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Two_clients_keep_their_own_settings()
    {
        await using var outbound = await Outbound.StartAsync(services: services =>
            services.AddModeratoHttpClient<ShippingClient>(
                "shipping",
                options => options.BaseAddress = new Uri("https://shipping.example/")));

        var monitor = outbound.Services.GetRequiredService<IOptionsMonitor<ModeratoHttpClientOptions>>();
        Assert.Equal(new Uri("https://shipping.example/"), monitor.Get("shipping").BaseAddress);
        Assert.Equal(new Uri("https://payments.example.com/"), monitor.Get("payments").BaseAddress);
    }
}

public sealed class ShippingClient(
    HttpClient http
)
{
    public HttpClient Http { get; } = http;
}
