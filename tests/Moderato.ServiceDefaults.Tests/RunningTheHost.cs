using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Moderato.ServiceDefaults.Tests;

public sealed class RunningTheHost
{
    [Fact]
    public async Task A_singleton_that_captures_a_scoped_service_stops_the_host_even_in_Production()
    {
        var failure = await Assert.ThrowsAnyAsync<AggregateException>(() => TestHost.StartAsync(
            build: builder =>
            {
                builder.Services.AddScoped<Scoped>();
                builder.Services.AddSingleton<SingletonHoldingScoped>();
            },
            environment: "Production"));

        Assert.Contains("scoped", failure.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_service_whose_dependency_is_not_registered_is_found_at_build_not_at_the_first_request()
    {
        var failure = await Assert.ThrowsAnyAsync<Exception>(() => TestHost.StartAsync(
            build: builder => builder.Services.AddSingleton<SingletonHoldingScoped>()));

        Assert.Contains("Scoped", failure.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Moderato",
        "MOD0302",
        Justification = "The real clock is the subject: the host must register it.")]
    public async Task The_system_clock_is_registered()
    {
        await using var host = await TestHost.StartAsync();

        Assert.Same(TimeProvider.System, host.Services.GetRequiredService<TimeProvider>());
    }

    [Fact]
    public async Task A_clock_the_app_registered_first_is_kept()
    {
        var fake = new FakeTimeProvider();

        await using var host = await TestHost.StartAsync(
            build: builder => builder.Services.AddSingleton<TimeProvider>(fake));

        Assert.Same(fake, host.Services.GetRequiredService<TimeProvider>());
    }

    [Fact]
    public async Task The_shutdown_timeout_follows_the_limits()
    {
        await using var host = await TestHost.StartAsync(
            configure: options => options.Limits.ShutdownTimeout = TimeSpan.FromSeconds(12));

        Assert.Equal(
            TimeSpan.FromSeconds(12),
            host.Services.GetRequiredService<IOptions<HostOptions>>().Value.ShutdownTimeout);
    }

    [Fact]
    public async Task Settings_come_from_configuration_over_code_defaults()
    {
        await using var host = await TestHost.StartAsync(
            configure: options => options.Limits.MaxRequestBodySize = 10,
            configuration: new() { ["Moderato:ServiceDefaults:Limits:MaxRequestBodySize"] = "2048" });

        Assert.Equal(
            2048,
            host.Services
                .GetRequiredService<IOptions<ModeratoServiceDefaultsOptions>>().Value.Limits.MaxRequestBodySize);
    }

    [Fact]
    public async Task A_wildcard_origin_is_refused()
    {
        var failure = await Assert.ThrowsAsync<OptionsValidationException>(() =>
            TestHost.StartAsync(configure: options => options.Cors.AllowedOrigins = ["*"]));

        Assert.Contains("wildcard", failure.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task An_origin_with_a_path_is_refused()
    {
        await Assert.ThrowsAsync<OptionsValidationException>(() =>
            TestHost.StartAsync(configure: options => options.Cors.AllowedOrigins = ["https://app.example.com/app"]));
    }

    [Fact]
    public async Task Out_of_range_limits_are_refused()
    {
        await Assert.ThrowsAsync<OptionsValidationException>(() =>
            TestHost.StartAsync(configure: options => options.Limits.MaxRequestBodySize = 0));
    }

    [Fact]
    public async Task An_out_of_range_time_limit_is_refused_with_the_setting_and_its_bounds()
    {
        var refusal = await Assert.ThrowsAsync<OptionsValidationException>(() =>
            TestHost.StartAsync(configure: options => options.Limits.RequestTimeout = TimeSpan.FromHours(2)));

        Assert.Contains(refusal.Failures, failure =>
            failure.Contains("RequestTimeout", StringComparison.Ordinal) && failure.Contains(
                "01:00:00",
                StringComparison.Ordinal));
    }

    [Fact]
    public void No_time_limit_uses_RangeAttribute_whose_lazy_conversion_breaks_hosts_started_in_parallel()
    {
        var sections = typeof(ModeratoServiceDefaultsOptions).GetProperties().Select(property => property.PropertyType);

        var lazyTimeRanges = sections
            .SelectMany(section => section.GetProperties())
            .Where(property => property.GetCustomAttributes(
                typeof(System.ComponentModel.DataAnnotations.RangeAttribute),
                inherit: true)
                .Cast<System.ComponentModel.DataAnnotations.RangeAttribute>()
                .Any(range => range.OperandType == typeof(TimeSpan)))
            .Select(property => $"{property.DeclaringType!.Name}.{property.Name}");

        Assert.Empty(lazyTimeRanges);
    }

    [Fact]
    public async Task Hosts_started_in_parallel_all_pass_options_validation()
    {
        var hosts = await Task.WhenAll(
            Enumerable.Range(0, 8).Select(
                _ => Task.Run(() => TestHost.StartAsync(), TestContext.Current.CancellationToken)));

        foreach (var host in hosts)
            await host.DisposeAsync();
        Assert.Equal(8, hosts.Length);
    }
}

public sealed class Scoped;

public sealed class SingletonHoldingScoped(
    Scoped scoped
)
{
    public Scoped Scoped { get; } = scoped;
}
