using System.Security.Claims;

namespace Moderato.Context.Tests;

public sealed class RunningAsASystemActor
{
    [Fact]
    public void Names_who_does_the_work() =>
        Assert.Equal(
            ("system:migrator", "system:job:nightly-import", "system:handler:shop.paid.v1", "integration:github"),
            (
                SystemActors.Migrator,
                SystemActors.Job("nightly-import"),
                SystemActors.Handler("shop.paid.v1"),
                SystemActors.Integration("github")));

    [Fact]
    public void Cuts_a_name_that_does_not_fit_its_column() =>
        Assert.Equal(SystemActors.MaxLength, SystemActors.Job(new string('x', 200)).Length);

    [Fact]
    public void Has_an_actor_and_no_user()
    {
        var accessor = new CurrentUserAccessor();

        accessor.RunAsSystem(SystemActors.Integration("github"));

        Assert.Equal(
            (null, "integration:github", null),
            (accessor.UserId, accessor.SystemActor, accessor.TriggeredByUserId));
        Assert.Equal("integration:github", SystemActors.Find(accessor.Principal));
        Assert.Null(accessor.Principal.FindFirst(ClaimTypes.NameIdentifier));
    }

    [Fact]
    public void Drops_the_rights_of_the_user_who_triggered_it()
    {
        var accessor = new CurrentUserAccessor();
        accessor.Set(
            "user-42",
            new ClaimsPrincipal(new ClaimsIdentity([new Claim("permission", "orders.read")], "Cookies")));

        accessor.RunAsSystem(SystemActors.Job("shop.export"));

        Assert.Equal((null, "user-42"), (accessor.UserId, accessor.TriggeredByUserId));
        Assert.Null(accessor.Principal.FindFirst("permission"));
    }

    [Fact]
    public void Refuses_a_user_in_the_same_scope()
    {
        var accessor = new CurrentUserAccessor();
        accessor.RunAsSystem(SystemActors.Job("shop.export"));

        Assert.Throws<InvalidOperationException>(() => accessor.Set("user-42"));
    }

    [Fact]
    public void Is_not_a_claim_a_token_can_bring()
    {
        var accessor = new CurrentUserAccessor();
        accessor.Set(
            "mallory",
            new ClaimsPrincipal(
                new ClaimsIdentity([new Claim("moderato:system-actor", SystemActors.Migrator)], "Bearer")));

        Assert.Null(accessor.SystemActor);
        Assert.Null(SystemActors.Find(accessor.Principal));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Rejects_an_empty_name(string actor) =>
        Assert.Throws<ArgumentException>(() => new CurrentUserAccessor().RunAsSystem(actor));

    [Fact]
    public void Rejects_a_name_that_does_not_fit_its_column() =>
        Assert.Throws<ArgumentException>(
            () => new CurrentUserAccessor().RunAsSystem(new string('x', SystemActors.MaxLength + 1)));
}
