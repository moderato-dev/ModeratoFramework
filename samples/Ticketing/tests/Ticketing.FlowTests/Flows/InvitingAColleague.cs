using System.Net;
using System.Text.RegularExpressions;
using Catalog.Application.Contracts;
using Moderato.Testing.Integration;
using Ticketing.FlowTests.Fixtures;
using Ticketing.Host.Roles;

namespace Ticketing.FlowTests.Flows;

[Trait("Category", "slow")]
public sealed partial class InvitingAColleague(
    SignInTicketingApi api
) : IClassFixture<SignInTicketingApi>
{
    private const string Nora = "nora@initech.example";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Only_the_invited_address_gets_in_and_is_admin_of_the_organisation_at_once()
    {
        using var admin = await api.AdminAsync(TicketingApi.Acme, Cancellation);
        using var invited = await admin.SendAsync(
            HttpMethod.Post,
            "/api/moderato/identity/invitations",
            new { email = Nora, roles = new[] { AdminRole.Name } });
        await invited.AssertStatusAsync(HttpStatusCode.NoContent);
        await api.SettleAsync(() => Task.FromResult(api.Mail.LastTo(Nora) is not null), Cancellation);
        var link = new Uri(Link().Match(api.Mail.LastTo(Nora)!.Text).Value);

        var stranger = await api.AcceptInvitationAsync(Visitor("mallory", "mallory@else.example"), link);
        var session = await api.AcceptInvitationAsync(Visitor("nora", Nora), link);

        Assert.Null(stranger);
        Assert.Equal(TicketingApi.Acme, session!.Value.GetProperty("tenantId").GetString());
        Assert.Contains(
            CatalogPermissions.HallsManage,
            session.Value.GetProperty("permissions").EnumerateArray().Select(permission => permission.GetString()));
    }

    private static FakeOidcUser Visitor(string id, string email) => new(id, id) { Email = email };

    [GeneratedRegex(@"https://\S+/account/accept-invitation#[^\s)>]+")]
    private static partial Regex Link();
}
