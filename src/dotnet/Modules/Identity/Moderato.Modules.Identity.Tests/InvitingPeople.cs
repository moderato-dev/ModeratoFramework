using System.Net;
using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Authorization;
using Moderato.Modules.Identity.AccountMail;

namespace Moderato.Modules.Identity.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class InvitingPeople(
    PerTenantIdentityDatabase database
) : IClassFixture<PerTenantIdentityDatabase>
{
    private const string Acme = TestTenants.Acme;

    [Fact]
    public async Task The_mail_names_the_inviter_and_the_tenant_and_keeps_the_token_out_of_every_request()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsAsync(Acme, "admin");
        var email = NewEmail();

        await app.InviteAsync(admin, email, ["auditor"]);

        var link = app.LinkTo(email);
        Assert.Equal(("/account/accept-invitation", ""), (link.AbsolutePath, link.Query));
        var mail = app.ModelOf(email);
        Assert.Equal(
            ("Grace", "Acme"),
            (mail.GetProperty("InvitedBy").GetString(), mail.GetProperty("Organisation").GetString()));
    }

    [Fact]
    public async Task The_list_shows_the_open_and_the_expired_invitations_of_the_tenant()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsAsync(Acme, "admin");
        using var other = await app.SignInAsAsync(TestTenants.Globex, "admin");
        var email = NewEmail();
        await app.InviteAsync(admin, email, ["auditor"], RolesApp.Unit);

        var open = await InvitationApp.FindAsync(admin, email);
        Assert.Equal(("auditor", "North", false), (open.Roles.Single().Role, open.UnitName, open.IsExpired));
        Assert.Equal(app.App.Time.GetUtcNow().AddDays(7), open.ExpiresAt);
        Assert.DoesNotContain(await InvitationApp.ListAsync(other), item => item.Email == email);

        app.App.Time.Advance(TimeSpan.FromDays(8));
        using var later = await app.SignInAsAsync(Acme, "admin");
        Assert.True((await InvitationApp.FindAsync(later, email)).IsExpired);
    }

    [Fact]
    public async Task An_address_of_a_user_or_with_an_invitation_is_told_to_the_administrator()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsAsync(Acme, "admin");
        using var other = await app.SignInAsAsync(TestTenants.Globex, "admin");
        var email = NewEmail();
        var token = await app.InviteAsync(admin, email, []);

        await AssertRefusedAsync(admin, email, [], HttpStatusCode.Conflict, "identity.invitation-already-sent");

        using var ada = app.App.CreateBrowser();
        Assert.Equal("/", await app.AcceptAsync(ada, token, InvitationApp.Person(email)));

        await AssertRefusedAsync(
            admin,
            email.ToUpperInvariant(),
            [],
            HttpStatusCode.Conflict,
            "identity.invitation-already-user");
        await app.InviteAsync(other, email, []);
    }

    [Fact]
    public async Task Nobody_invites_with_rights_they_may_not_give()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsAsync(Acme, "admin");
        using var inviter = await app.SignInAsAsync(Acme, "inviter");
        using var stranger = await app.SignInAsAsync(Acme, "auditor");

        await AssertRefusedAsync(
            admin,
            NewEmail(),
            ["teller"],
            HttpStatusCode.UnprocessableEntity,
            "identity.permissions-not-held");
        await AssertRefusedAsync(
            inviter,
            NewEmail(),
            ["auditor"],
            HttpStatusCode.UnprocessableEntity,
            "identity.permissions-not-held");
        await AssertRefusedAsync(admin, NewEmail(), ["ghost"], HttpStatusCode.NotFound, "identity.role-not-found");
        await app.InviteAsync(inviter, NewEmail(), []);
        using var refused = await InvitationApp.TryInviteAsync(stranger, NewEmail(), []);
        await refused.AssertStatusAsync(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task An_administrator_of_a_unit_invites_and_sees_only_there()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsAsync(Acme, "admin");
        using var unitAdmin = await app.SignInAsAsync(Acme);
        await app.GiveOnUnitAsync(Acme, unitAdmin, "unit-admin", RolesApp.Branch);
        var (inBranch, inDistrict) = (NewEmail(), NewEmail());

        await app.InviteAsync(unitAdmin, inBranch, ["auditor"], RolesApp.Branch);
        await app.InviteAsync(admin, inDistrict, ["auditor"], RolesApp.Unit);

        await AssertRefusedAsync(
            unitAdmin,
            NewEmail(),
            ["auditor"],
            HttpStatusCode.UnprocessableEntity,
            "identity.permissions-not-held",
            RolesApp.Unit);
        await AssertRefusedAsync(
            unitAdmin,
            NewEmail(),
            [],
            HttpStatusCode.UnprocessableEntity,
            "identity.permissions-not-held");
        await AssertRefusedAsync(
            unitAdmin,
            NewEmail(),
            [],
            HttpStatusCode.UnprocessableEntity,
            "identity.invitation-without-role",
            RolesApp.Branch);
        Assert.Equal([inBranch], (await InvitationApp.ListAsync(unitAdmin)).Select(item => item.Email));
        var hidden = await InvitationApp.FindAsync(admin, inDistrict);
        using var withdrawn = await InvitationApp.WithdrawAsync(unitAdmin, hidden.InvitationId);
        await withdrawn.AssertStatusAsync(HttpStatusCode.NotFound);
        using var sent = await InvitationApp.SendAgainAsync(unitAdmin, hidden.InvitationId);
        await sent.AssertStatusAsync(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Every_step_is_in_the_audit_and_the_token_is_nowhere()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsAsync(Acme, "admin");
        var (email, withdrawn) = (NewEmail(), NewEmail());
        var first = await app.InviteAsync(admin, email, ["auditor"]);
        var invitation = await InvitationApp.FindAsync(admin, email);
        app.App.Time.Advance(TimeSpan.FromMinutes(1));
        using var sent = await InvitationApp.SendAgainAsync(admin, invitation.InvitationId);
        await sent.AssertStatusAsync(HttpStatusCode.NoContent);
        var second = app.TokenOf(email);
        using var ada = app.App.CreateBrowser();
        Assert.Equal("/", await app.AcceptAsync(ada, second, InvitationApp.Person(email)));
        var third = await app.InviteAsync(admin, withdrawn, []);
        using var deleted = await InvitationApp.WithdrawAsync(
            admin,
            (await InvitationApp.FindAsync(admin, withdrawn)).InvitationId);
        await deleted.AssertStatusAsync(HttpStatusCode.NoContent);

        var audit = await app.OutboxAsync("identity.audit-recorded.v1");
        var steps = audit
            .Select(record => JsonElement.Parse(record))
            .Where(record => record.GetProperty("entityType").GetString() == "invitation"
                && record.GetProperty("entityId").GetString() == invitation.InvitationId.ToString())
            .Select(record => record.GetProperty("scopeKey").GetString());
        Assert.Equal(
            [
                "audit.identity.invitation-accepted",
                "audit.identity.invitation-sent",
                "audit.identity.invitation-sent-again",
            ],
            steps.Order(StringComparer.Ordinal));
        Assert.Contains(audit, record =>
            record.Contains("\"audit.identity.invitation-withdrawn\"", StringComparison.Ordinal));
        var stored = await app.OutboxAsync();
        string[] secrets =
        [
            first, second, third,
            InvitationToken.HashOf(first), InvitationToken.HashOf(second), InvitationToken.HashOf(third),
        ];
        Assert.All(secrets, secret =>
            Assert.DoesNotContain(stored, body => body.Contains(secret, StringComparison.Ordinal)));
        Assert.All((string[])[first, second, third], token =>
            Assert.DoesNotContain(app.Log.All, line => line.Contains(token, StringComparison.Ordinal)));
        Assert.NotEmpty(app.Log.All);
        // The mail itself is recorded with its recipient, as every mail.
        Assert.DoesNotContain(
            audit.Where(record => !record.Contains("audit.mail.queued", StringComparison.Ordinal)),
            record => record.Contains(email, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void An_ai_client_never_reaches_it() =>
        Assert.NotNull(typeof(ManageInvitations).GetCustomAttribute<OnlyInAppAttribute>());

    [Fact]
    public void The_app_does_not_start_without_choosing_who_can_accept()
    {
        var builder = WebApplication.CreateSlimBuilder();

        Assert.Throws<ArgumentOutOfRangeException>(() => builder.AddIdentityModule(identity => identity
            .UseSqlServer("Server=none")
            .ManageRoles()
            .AddInvitations(default)));
    }

    private static string NewEmail() => $"{Guid.NewGuid():N}@contoso.test";

    private static async Task AssertRefusedAsync(
        Browser admin,
        string email,
        string[] roles,
        HttpStatusCode status,
        string code,
        Guid? unit = null)
    {
        using var refused = await InvitationApp.TryInviteAsync(admin, email, roles, unit);
        await refused.AssertStatusAsync(status);
        Assert.Contains(
            code,
            await refused.Content.ReadAsStringAsync(TestContext.Current.CancellationToken),
            StringComparison.Ordinal);
    }

    private Task<InvitationApp> StartAsync() => InvitationApp.StartAsync(database.Database.ConnectionString);
}
