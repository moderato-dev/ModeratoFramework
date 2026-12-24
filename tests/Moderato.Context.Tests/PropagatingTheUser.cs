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
    public void Carries_a_system_actor_and_who_triggered_it()
    {
        using var job = _provider.CreateScope();
        var actor = job.ServiceProvider.GetRequiredService<CurrentUserAccessor>();
        actor.Set("user-42");
        actor.RunAsSystem(SystemActors.Job("shop.export"));

        var headers = job.ServiceProvider.GetRequiredService<IContextPropagator>().Capture();
        using var next = _provider.CreateScope();
        using var restored = next.ServiceProvider.GetRequiredService<IContextPropagator>()
            .Restore(headers, next.ServiceProvider);

        Assert.False(headers.ContainsKey(ContextHeaders.UserId));
        var user = next.ServiceProvider.GetRequiredService<ICurrentUser>();
        Assert.Equal(
            (null, "system:job:shop.export", "user-42"),
            (user.UserId, user.SystemActor, user.TriggeredByUserId));
    }

    [Fact]
    public void Keeps_the_first_user_when_a_job_sends_a_message()
    {
        using var handler = _provider.CreateScope();
        using var restored = handler.ServiceProvider.GetRequiredService<IContextPropagator>().Restore(
            new Dictionary<string, string>
            {
                [ContextHeaders.SystemActor] = "system:job:shop.export",
                [ContextHeaders.TriggeredByUserId] = "user-42"
            },
            handler.ServiceProvider);
        var user = handler.ServiceProvider.GetRequiredService<CurrentUserAccessor>();

        user.RunAsSystem(SystemActors.Handler("shop.exported.v1"));

        Assert.Equal(("system:handler:shop.exported.v1", "user-42"), (user.SystemActor, user.TriggeredByUserId));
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
