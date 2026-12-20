using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Authorization.Tests.Fixtures;

namespace Moderato.Authorization.Tests;

public sealed class CheckingAnOperationOnAResource : IDisposable
{
    private readonly ServiceProvider _provider = new ServiceCollection()
        .AddLogging()
        .AddAuthorizationCore()
        .AddSingleton<IAuthorizationHandler, DocumentAuthorizationHandler>()
        .BuildServiceProvider(validateScopes: true);

    public void Dispose() => _provider.Dispose();

    [Fact]
    public async Task Allows_what_the_resource_handler_allows()
    {
        var user = Principal(new Claim(ClaimTypes.NameIdentifier, "alice"));

        Assert.True(await Authorization.CanAsync(user, new Document("alice"), DocumentOperations.Read));
    }

    [Fact]
    public async Task Denies_what_no_handler_allows()
    {
        var user = Principal(new Claim(ClaimTypes.NameIdentifier, "bob"));

        Assert.False(await Authorization.CanAsync(user, new Document("alice"), DocumentOperations.Read));
    }

    private IAuthorizationService Authorization => _provider.GetRequiredService<IAuthorizationService>();

    private static ClaimsPrincipal Principal(params Claim[] claims) => new(new ClaimsIdentity(claims, "Test"));
}
