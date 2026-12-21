using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;

namespace Moderato.Testing.Integration.Tests;

public sealed class TheTestAuthenticationScheme
{
    private static async Task<AuthenticateResult> AuthenticateAsync(string environmentName, string? userId)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IHostEnvironment>(new HostingEnvironment { EnvironmentName = environmentName });
        services.AddModeratoTestAuthentication();
        await using var provider = services.BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = provider };
        if (userId is not null)
            context.Request.Headers[TestAuthenticationHeaders.UserId] = userId;
        return await context.AuthenticateAsync();
    }

    [Fact]
    public async Task Is_the_default_scheme_once_added()
    {
        var result = await AuthenticateAsync(Environments.Development, "u1");

        Assert.True(result.Succeeded);
        Assert.Equal(TestAuthentication.SchemeName, result.Ticket.AuthenticationScheme);
    }

    [Fact]
    public async Task Without_the_user_header_nobody_is_signed_in()
    {
        var result = await AuthenticateAsync(Environments.Development, userId: null);

        Assert.True(result.None);
    }

    [Fact]
    public async Task Refuses_to_run_in_Production()
    {
        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => AuthenticateAsync(Environments.Production, "u1"));

        Assert.Contains("Production", error.Message, StringComparison.Ordinal);
    }
}
