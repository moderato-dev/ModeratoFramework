using System.Security.Claims;
using Moderato.Context;

namespace Moderato.Authorization.Tests;

public sealed class ReadingThePrincipal
{
    [Fact]
    public void Has_a_permission_it_carries_as_a_permission_claim() =>
        Assert.True(
            Principal(new Claim(ModeratoClaimTypes.Permission, "documents.read")).HasPermission("documents.read"));

    [Fact]
    public void Lacks_a_permission_it_does_not_carry() =>
        Assert.False(
            Principal(new Claim(ModeratoClaimTypes.Permission, "documents.read")).HasPermission("documents.delete"));

    [Theory]
    [InlineData(null, true)]
    [InlineData("", false)]
    [InlineData("documents.read-own", false)]
    [InlineData("documents.create documents.read", true)]
    public void The_limit_of_an_application_leaves_out_every_other_permission(string? limit, bool isWithin)
    {
        var principal = limit is null ? Principal() : Principal(new Claim(ModeratoClaimTypes.PermissionLimit, limit));

        Assert.Equal(isWithin, principal.IsWithinPermissionLimit("documents.read"));
    }

    [Fact]
    public void Lacks_every_permission_when_anonymous() =>
        Assert.False(
            new ClaimsPrincipal(
                new ClaimsIdentity([new Claim(ModeratoClaimTypes.Permission, "documents.read")])).HasPermission(
                    "documents.read"));

    [Theory]
    [InlineData("documents.read", true)]
    [InlineData("tenants.create", false)]
    public void Has_every_permission_within_its_tenant_as_a_system_actor(string permission, bool isHeld)
    {
        var actor = new CurrentUserAccessor();
        actor.RunAsSystem(SystemActors.Job("docs.export"));

        Assert.Equal(isHeld, actor.Principal.HasPermission(permission));
    }

    [Fact]
    public void Reads_a_permission_from_the_claim_type_the_app_configured() =>
        Assert.True(
            Principal(new Claim("scope", "documents.read")).HasPermission("documents.read", claimType: "scope"));

    [Fact]
    public void Finds_the_user_id_in_the_name_identifier_claim() =>
        Assert.Equal(
            "alice",
            Principal(new Claim(ClaimTypes.NameIdentifier, "alice"), new Claim("sub", "other")).FindUserId());

    [Fact]
    public void Finds_the_user_id_in_the_sub_claim_without_a_name_identifier() =>
        Assert.Equal("alice", Principal(new Claim("sub", "alice")).FindUserId());

    [Fact]
    public void Finds_the_user_id_of_the_current_user_before_the_name_identifier() =>
        Assert.Equal("object-42", new ClaimsPrincipal([
            new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "subject-42")], "Bearer"),
            new ClaimsIdentity([new Claim(ModeratoClaimTypes.CurrentUserId, "object-42")], "Moderato.Context"),
        ]).FindUserId());

    [Fact]
    public void Finds_no_user_id_when_anonymous() =>
        Assert.Null(
            new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "alice")])).FindUserId());

    private static ClaimsPrincipal Principal(params Claim[] claims) => new(new ClaimsIdentity(claims, "Test"));
}
