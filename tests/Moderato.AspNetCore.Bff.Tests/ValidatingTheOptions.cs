using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.Bff.Tests;

/// <summary>A misconfigured BFF fails at start, not at the first login.</summary>
public sealed class ValidatingTheOptions
{
    [Theory]
    [InlineData("Moderato:Bff:Authority", "", "Authority")]
    [InlineData("Moderato:Bff:Authority", "http://idp.example/realms/app", "Authority")]
    [InlineData("Moderato:Bff:ClientId", "", "ClientId")]
    [InlineData("Moderato:Bff:IdleTimeout", "00:00:00", "IdleTimeout")]
    [InlineData("Moderato:Bff:AbsoluteLifetime", "00:10:00", "AbsoluteLifetime")]
    [InlineData("Moderato:Bff:CookieName", "bff", "CookieName")]
    public async Task The_host_does_not_start_with_an_invalid_setting(string key, string value, string named)
    {
        var exception = await Assert.ThrowsAsync<OptionsValidationException>(() => BffApp.StartAsync(new Dictionary<string, string?> { [key] = value }));

        Assert.Contains(named, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_plain_http_authority_is_accepted_on_loopback_for_a_local_Keycloak()
    {
        await using var app = await BffApp.StartAsync(new Dictionary<string, string?> { ["Moderato:Bff:Authority"] = "http://localhost:8080/realms/app" });

        Assert.NotNull(app.Services);
    }
}
