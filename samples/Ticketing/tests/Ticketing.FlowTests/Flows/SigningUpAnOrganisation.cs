using System.Net;
using System.Text.Json;
using Catalog.Application.Contracts.SigningUp.Requests;
using Catalog.Application.Contracts.SigningUp.Responses;
using Catalog.Application.Contracts;
using Microsoft.Data.SqlClient;
using Moderato.MultiTenancy.Primitives;
using Moderato.Testing.Integration;
using Ticketing.FlowTests.Fixtures;

namespace Ticketing.FlowTests.Flows;

[Trait("Category", "slow")]
public sealed class SigningUpAnOrganisation(
    SignInTicketingApi api
) : IClassFixture<SignInTicketingApi>
{
    private const string Nora = "nora@initech.example";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_organiser_signs_in_as_admin_of_an_organisation_with_a_first_hall()
    {
        using var response = await SignUpAsync("initech-events", "Main hall");
        await response.AssertStatusAsync(HttpStatusCode.OK);
        var signedUp = await response.ReadAsync<SignUpResponse>();

        var stranger = await api.SessionAsync(Visitor("mallory", "mallory@else.example"), signedUp.SignInPath);
        var session = await api.SessionAsync(Visitor("nora", Nora), signedUp.SignInPath);

        Assert.Null(stranger);
        Assert.Equal(signedUp.TenantId.ToString(), session!.Value.GetProperty("tenantId").GetString());
        Assert.Contains(CatalogPermissions.HallsManage, PermissionsOf(session.Value));
        using var admin = api.Client(signedUp.TenantId.ToString(), "nora", CatalogPermissions.Read);
        using var halls = await admin.SendAsync(HttpMethod.Get, "/api/catalog/halls");
        Assert.Contains("Main hall", await halls.Content.ReadAsStringAsync(Cancellation), StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_address_that_is_refused_leaves_no_organisation_and_no_hall_behind()
    {
        using var refused = await SignUpAsync("umbrella-events", "Umbrella hall", adminEmail: "nora");
        var tenants = await CountAsync("SELECT COUNT(*) FROM [tenants].Tenants WHERE Slug = 'umbrella-events'");
        var halls = await CountAsync("SELECT COUNT(*) FROM [catalog].Halls WHERE Name = 'Umbrella hall'");
        using var again = await SignUpAsync("umbrella-events", "Umbrella hall");

        await refused.AssertValidationProblemAsync(nameof(SignUpRequest.AdminEmail));
        Assert.Equal((0, 0), (tenants, halls));
        await again.AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_name_in_use_is_refused()
    {
        using var response = await SignUpAsync("acme-events", "Main hall");

        var problem = await response.AssertProblemAsync(HttpStatusCode.Conflict, "tenants.slug-taken");
        Assert.Contains("\"field\":\"Slug\"", problem.Extensions["fieldErrors"]?.ToString(), StringComparison.Ordinal);
    }

    private async Task<HttpResponseMessage> SignUpAsync(string slug, string hallName, string adminEmail = Nora)
    {
        using var visitor = api.CreateAnonymousClient();
        return await visitor.SendAsync(HttpMethod.Post, "/api/sign-up", new SignUpRequest
        {
            OrganisationName = slug,
            Slug = TenantSlug.From(slug),
            AdminEmail = adminEmail,
            HallName = hallName,
        });
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Security",
        "CA2100",
        Justification = "The test's own literals.")]
    private async Task<int> CountAsync(string query)
    {
        await using var connection = new SqlConnection(api.Database.ConnectionString);
        await connection.OpenAsync(Cancellation);
        await using var command = new SqlCommand(query, connection);
        return (int)(await command.ExecuteScalarAsync(Cancellation))!;
    }

    // The identity provider knows no tenant of these users.
    private static FakeOidcUser Visitor(string id, string email) => new(id, id) { Email = email };

    private static IEnumerable<string?> PermissionsOf(JsonElement session) =>
        session.GetProperty("permissions").EnumerateArray().Select(permission => permission.GetString());
}
