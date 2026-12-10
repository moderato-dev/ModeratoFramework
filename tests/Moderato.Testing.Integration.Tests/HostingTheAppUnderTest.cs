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
        app.WithConnectionString(TestAppSettings.ConnectionStringName, "Server=test-sql;Initial Catalog=moderato_test_x");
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

        Assert.Equal(now, await client.GetFromJsonAsync<DateTimeOffset>(new Uri("/time", UriKind.Relative), Cancellation));
    }

    [Fact]
    public async Task A_port_is_replaced_by_a_fake()
    {
        await using var app = new ModeratoWebApplicationFactory<Program>();
        app.ReplaceService<IGreeter>(new FakeGreeter("Hello from the fake"));
        using var client = app.CreateAnonymousClient();

        Assert.Equal("Hello from the fake", await client.GetStringAsync(new Uri("/greeting", UriKind.Relative), Cancellation));
    }

    [Fact]
    public async Task Services_can_be_configured_after_the_app_registered_its_own()
    {
        await using var app = new ModeratoWebApplicationFactory<Program>();
        app.ConfigureServices(services => services.AddSingleton<IGreeter>(new FakeGreeter("Registered last")));
        using var client = app.CreateAnonymousClient();

        Assert.Equal("Registered last", await client.GetStringAsync(new Uri("/greeting", UriKind.Relative), Cancellation));
    }

    [Fact]
    public async Task Configuration_cannot_change_once_the_app_has_started()
    {
        await using var app = new ModeratoWebApplicationFactory<Program>();
        app.StartServer();

        Assert.Throws<InvalidOperationException>(() => app.WithSetting("Key", "value"));
        Assert.Throws<InvalidOperationException>(() => app.ReplaceService<IGreeter>(new FakeGreeter("too late")));
    }
}
