using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Authorization.Tests.Fixtures;
using Moderato.Context;

namespace Moderato.Authorization.Tests;

/// <summary>
/// A handler checks <c>ICurrentUser.Principal</c>: the request's principal over HTTP, the restored user in a message or job
/// (both restore the context headers in a new scope). The owner rule gives the same answer on every edge.
/// </summary>
public sealed class AuthorizingAlikeOverEveryEdge : IDisposable
{
    private readonly ServiceProvider _provider = new ServiceCollection()
        .AddLogging()
        .AddModeratoContext()
        .AddAuthorizationCore()
        .AddSingleton<IAuthorizationHandler, DocumentAuthorizationHandler>()
        .BuildServiceProvider(validateScopes: true);

    public void Dispose() => _provider.Dispose();

    [Theory]
    [InlineData("alice", true)]
    [InlineData("bob", false)]
    public async Task Answers_the_same_over_http_and_in_a_message_or_job(string caller, bool isAllowed)
    {
        var document = new Document("alice");

        using var request = _provider.CreateScope();
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, caller)], "Cookies"));
        request.ServiceProvider.GetRequiredService<CurrentUserAccessor>().Set(caller, principal);
        var headers = request.ServiceProvider.GetRequiredService<IContextPropagator>().Capture();

        using var restored = _provider.CreateScope();
        using var context = restored.ServiceProvider.GetRequiredService<IContextPropagator>().Restore(headers, restored.ServiceProvider);

        Assert.Equal(isAllowed, await CanReadAsync(request.ServiceProvider, document));
        Assert.Equal(isAllowed, await CanReadAsync(restored.ServiceProvider, document));
    }

    [Fact]
    public async Task Denies_system_work_without_a_user()
    {
        using var scope = _provider.CreateScope();

        Assert.False(await CanReadAsync(scope.ServiceProvider, new Document("alice")));
    }

    private static Task<bool> CanReadAsync(IServiceProvider scope, Document document) =>
        scope.GetRequiredService<IAuthorizationService>()
            .CanAsync(scope.GetRequiredService<ICurrentUser>().Principal, document, DocumentOperations.Read);
}
