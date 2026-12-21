using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Context.Tests;

public sealed class PropagatingTheUser : IDisposable
{
    private readonly ServiceProvider _provider = new ServiceCollection().AddModeratoContext().BuildServiceProvider(
        validateScopes: true);

    public void Dispose() => _provider.Dispose();

    [Fact]
    public void Captures_the_user_id_of_the_scope_never_a_token()
    {
        using var scope = _provider.CreateScope();
        scope.ServiceProvider.GetRequiredService<CurrentUserAccessor>().Set("user-42");

        var headers = scope.ServiceProvider.GetRequiredService<IContextPropagator>().Capture();

        Assert.Equal("user-42", headers[ContextHeaders.UserId]);
    }

    [Fact]
    public void Captures_no_user_id_for_an_anonymous_scope()
    {
        using var scope = _provider.CreateScope();

        var headers = scope.ServiceProvider.GetRequiredService<IContextPropagator>().Capture();

        Assert.False(headers.ContainsKey(ContextHeaders.UserId));
    }

    [Fact]
    public void Restores_the_user_id_into_the_new_scope()
    {
        using var scope = _provider.CreateScope();

        using var restored = scope.ServiceProvider.GetRequiredService<IContextPropagator>()
            .Restore(new Dictionary<string, string> { [ContextHeaders.UserId] = "user-42" }, scope.ServiceProvider);

        Assert.Equal("user-42", scope.ServiceProvider.GetRequiredService<ICurrentUser>().UserId);
    }

    [Fact]
    public void Restores_a_principal_of_the_user_id_without_its_permissions()
    {
        using var scope = _provider.CreateScope();

        using var restored = scope.ServiceProvider.GetRequiredService<IContextPropagator>()
            .Restore(new Dictionary<string, string> { [ContextHeaders.UserId] = "user-42" }, scope.ServiceProvider);

        var principal = scope.ServiceProvider.GetRequiredService<ICurrentUser>().Principal;
        Assert.Equal("user-42", principal.FindFirst(ClaimTypes.NameIdentifier)?.Value);
        Assert.All(principal.Claims, claim => Assert.Equal("user-42", claim.Value));
    }

    [Fact]
    public void Leaves_the_new_scope_anonymous_without_a_user_id()
    {
        using var scope = _provider.CreateScope();

        using var restored = scope.ServiceProvider.GetRequiredService<IContextPropagator>()
            .Restore(new Dictionary<string, string>(), scope.ServiceProvider);

        Assert.Null(scope.ServiceProvider.GetRequiredService<ICurrentUser>().UserId);
    }
}
