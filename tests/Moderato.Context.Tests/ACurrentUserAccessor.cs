using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Context.Tests;

public sealed class ACurrentUserAccessor
{
    [Fact]
    public void Is_anonymous_until_a_user_is_set() => Assert.Null(new CurrentUserAccessor().UserId);

    [Fact]
    public void Holds_the_user_id_once_set()
    {
        var accessor = new CurrentUserAccessor();

        accessor.Set("user-42");

        Assert.Equal("user-42", accessor.UserId);
    }

    [Fact]
    public void Accepts_the_same_user_again()
    {
        var accessor = new CurrentUserAccessor();
        accessor.Set("user-42");

        accessor.Set("user-42");

        Assert.Equal("user-42", accessor.UserId);
    }

    [Fact]
    public void Refuses_another_user_once_set()
    {
        var accessor = new CurrentUserAccessor();
        accessor.Set("user-42");

        Assert.Throws<InvalidOperationException>(() => accessor.Set("user-43"));
    }

    [Fact]
    public void Has_an_anonymous_principal_until_a_user_is_set() =>
        Assert.False(new CurrentUserAccessor().Principal.Identity?.IsAuthenticated);

    [Fact]
    public void Has_a_principal_of_the_user_id_when_only_the_id_is_set()
    {
        var accessor = new CurrentUserAccessor();

        accessor.Set("user-42");

        Assert.True(accessor.Principal.Identity?.IsAuthenticated);
        Assert.Equal("user-42", accessor.Principal.FindFirst(ClaimTypes.NameIdentifier)?.Value);
    }

    [Fact]
    public void Keeps_the_principal_the_edge_signed_in()
    {
        var accessor = new CurrentUserAccessor();
        var principal = new ClaimsPrincipal(
            new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, "user-42"), new Claim("permission", "orders.read")],
                "Cookies"));

        accessor.Set("user-42", principal);

        Assert.Equal("orders.read", accessor.Principal.FindFirst("permission")?.Value);
        Assert.Equal("Cookies", accessor.Principal.Identity?.AuthenticationType);
        Assert.Equal("user-42", accessor.Principal.FindFirst("moderato:user-id")?.Value);
    }

    [Fact]
    public void Leaves_the_principal_the_edge_signed_in_unchanged_so_a_session_stores_only_its_own_claims()
    {
        var accessor = new CurrentUserAccessor();
        var principal = new ClaimsPrincipal(
            new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "user-42")], "Cookies"));

        accessor.Set("user-42", principal);

        Assert.Single(principal.Identities);
        Assert.Single(principal.Claims);
    }

    [Fact]
    public void Accepts_the_same_principal_again()
    {
        var accessor = new CurrentUserAccessor();
        var principal = new ClaimsPrincipal(
            new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "user-42")], "Cookies"));
        accessor.Set("user-42", principal);

        accessor.Set("user-42", principal);

        Assert.Equal("user-42", accessor.UserId);
    }

    [Fact]
    public void Refuses_another_principal_once_set()
    {
        var accessor = new CurrentUserAccessor();
        accessor.Set(
            "user-42",
            new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "user-42")], "Cookies")));

        Assert.Throws<InvalidOperationException>(
            () => accessor.Set("user-42", new ClaimsPrincipal(new ClaimsIdentity([], "Cookies"))));
    }

    [Fact]
    public void Has_the_principal_of_the_user_set_after_the_principal_was_read()
    {
        var accessor = new CurrentUserAccessor();
        _ = accessor.Principal;

        accessor.Set("user-42");

        Assert.True(accessor.Principal.Identity?.IsAuthenticated);
        Assert.Equal("user-42", accessor.Principal.FindFirst(ClaimTypes.NameIdentifier)?.Value);
    }

    [Fact]
    public void Keeps_the_principal_the_edge_signed_in_after_the_principal_was_read()
    {
        var accessor = new CurrentUserAccessor();
        _ = accessor.Principal;
        var principal = new ClaimsPrincipal(
            new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "user-42")], "Cookies"));

        accessor.Set("user-42", principal);

        Assert.Equal("Cookies", accessor.Principal.Identity?.AuthenticationType);
        Assert.Equal("user-42", accessor.Principal.FindFirst(ClaimTypes.NameIdentifier)?.Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Rejects_an_empty_user_id(string userId) =>
        Assert.Throws<ArgumentException>(() => new CurrentUserAccessor().Set(userId));

    [Fact]
    public void Is_the_current_user_of_its_scope()
    {
        using var provider = new ServiceCollection().AddModeratoContext().BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();

        scope.ServiceProvider.GetRequiredService<CurrentUserAccessor>().Set("user-42");

        Assert.Equal("user-42", scope.ServiceProvider.GetRequiredService<ICurrentUser>().UserId);
    }
}
