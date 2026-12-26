using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.Bff.Tests;

/// <summary>A misconfigured BFF fails at start, not at the first login.</summary>
public sealed class ValidatingTheOptions
{
    [Theory]
    [InlineData("Moderato:Bff:Authority", "", "Authority")]
    [InlineData("Moderato:Bff:Authority", "http://idp.example/realms/app", "Authority")]
    [InlineData("Moderato:Bff:ClientId", "", "ClientId")]
    [InlineData("Moderato:Bff:Session:LockAfter", "00:00:10", "LockAfter")]
    [InlineData("Moderato:Bff:CookieName", "bff", "CookieName")]
    [InlineData("Moderato:Bff:LocalSignInRateLimit:UserNamePermitLimit", "0", "UserNamePermitLimit")]
    [InlineData("Moderato:Bff:LocalSignInRateLimit:UserNameWindow", "00:00:00", "UserNameWindow")]
    [InlineData("Moderato:Bff:LocalSignInRateLimit:IpPermitLimit", "0", "IpPermitLimit")]
    [InlineData("Moderato:Bff:LocalSignInRateLimit:IpWindow", "00:00:00", "IpWindow")]
    public async Task The_host_does_not_start_with_an_invalid_setting(string key, string value, string named)
    {
        var exception = await Assert.ThrowsAsync<OptionsValidationException>(
            () => BffApp.StartAsync(new Dictionary<string, string?> { [key] = value }));

        Assert.Contains(named, exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("IdleTimeout", "00:00:00")]
    [InlineData("AbsoluteLifetime", "00:00:10")]
    [InlineData("RecheckInterval", "00:00:00")]
    public async Task The_host_does_not_start_with_a_session_time_below_a_minute(string setting, string value)
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => BffApp.StartAsync(
                new Dictionary<string, string?> { [$"{BffSessionSettings.Section}:{setting}"] = value }));

        Assert.Contains(setting, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_in_memory_session_store_is_refused_in_production()
    {
        var exception = await Assert.ThrowsAsync<OptionsValidationException>(
            () => BffApp.StartAsync(environmentName: "Production", hasSessionStore: false));

        Assert.Contains("session store", exception.Message, StringComparison.Ordinal);
        Assert.Contains("Production", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_additional_sign_in_scheme_that_is_not_a_registered_authentication_scheme_refuses_to_start()
    {
        var exception = await Assert.ThrowsAsync<OptionsValidationException>(
            () => BffApp.StartAsync(configure: bff => bff.AdditionalSignInSchemes.Add("windwos")));

        Assert.Contains("windwos", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_session_cookie_scheme_itself_is_refused_as_an_additional_sign_in_scheme()
    {
        var exception = await Assert.ThrowsAsync<OptionsValidationException>(
            () => BffApp.StartAsync(configure: bff => bff.AdditionalSignInSchemes.Add(BffDefaults.CookieScheme)));

        Assert.Contains(BffDefaults.CookieScheme, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_plain_http_authority_is_accepted_on_loopback_for_the_local_fake_provider()
    {
        await using var app = await BffApp.StartAsync(
            new Dictionary<string, string?> { ["Moderato:Bff:Authority"] = "http://localhost:8080/realms/app" });

        Assert.NotNull(app.Services);
    }

    [Theory]
    [InlineData("Production", "http://localhost:5290")]
    [InlineData("Staging", "http://localhost:5290")]
    [InlineData("Production", "https://127.0.0.1:5290")]
    [InlineData("Production", "https://[::1]:5290")]
    public async Task A_loopback_authority_outside_development_or_testing_refuses_to_start(
        string environment,
        string authority)
    {
        var exception = await Assert.ThrowsAsync<OptionsValidationException>(() => BffApp.StartAsync(
            new Dictionary<string, string?> { ["Moderato:Bff:Authority"] = authority }, environmentName: environment));

        Assert.Contains("Moderato:Bff:Authority", exception.Message, StringComparison.Ordinal);
        Assert.Contains(environment, exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Testing")]
    public async Task A_loopback_authority_in_development_or_testing_starts(string environment)
    {
        await using var app = await BffApp.StartAsync(
            new Dictionary<string, string?> { ["Moderato:Bff:Authority"] = "http://localhost:5290" },
            environmentName: environment);

        Assert.NotNull(app.Services);
    }

    [Fact]
    public async Task Building_the_pipeline_reads_no_options_so_the_build_time_document_run_can_skip_their_validation()
    {
        // The build-time OpenAPI run (GetDocument.Insider) builds the pipeline in Production and skips the start-up
        // validation: an app generated with --auth fake has no production authority (#158).
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?> { ["Moderato:Bff:ClientId"] = "app-bff" });
        builder.AddModeratoBff();
        await using var app = builder.Build();

        Assert.Null(Record.Exception(() => app.UseModeratoBff()));
    }

    [Fact]
    public async Task Listing_the_schemes_validates_no_options_so_the_build_time_document_run_can_list_them()
    {
        // The OpenAPI document run reads the authentication schemes; an app generated with --auth fake has no
        // production authority.
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?> { ["Moderato:Bff:ClientId"] = "app-bff" });
        builder.AddModeratoBff();
        await using var app = builder.Build();

        var schemes = await app.Services.GetRequiredService<IAuthenticationSchemeProvider>().GetAllSchemesAsync();

        Assert.Equal([BffDefaults.CookieScheme], schemes.Select(scheme => scheme.Name));
    }
}
