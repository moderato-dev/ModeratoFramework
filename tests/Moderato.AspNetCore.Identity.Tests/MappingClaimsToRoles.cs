using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Bff;

namespace Moderato.AspNetCore.Identity.Tests;

public sealed class MappingClaimsToRoles
{
    private const string Mapping = "Moderato:Identity:ClaimMappings:0";

    [Theory]
    [InlineData("roles", "bank-teller", true)]
    [InlineData("groups", "bank-teller", false)]
    [InlineData("roles", "BANK-TELLER", false)]
    public async Task A_claim_gives_the_role_when_its_type_and_value_both_match(
        string claimType,
        string value,
        bool isTeller)
    {
        await using var app = await IdentityApp.StartAsync(settings: Settings(claimType, value, "teller"));
        using var browser = await app.SignedInBrowserAsync(
            new FakeOidcUser("mapped", "Mapped") { Roles = ["bank-teller"] });

        var user = await SigningInAsAPersona.UserAsync(browser);

        Assert.Equal(
            isTeller ? [IdentityApp.OpenAccounts, IdentityApp.ReadAccounts] : [],
            user.GetProperty("permissions").EnumerateArray().Select(permission => permission.GetString()));
    }

    [Fact]
    public async Task An_incomplete_mapping_stops_the_start()
    {
        var exception = await Assert.ThrowsAsync<OptionsValidationException>(
            () => IdentityApp.StartAsync(settings: Settings("groups", "", "teller")));

        Assert.Contains("ClaimMappings:0", exception.Message, StringComparison.Ordinal);
    }

    private static Dictionary<string, string?> Settings(string claimType, string value, string role) => new(
        IdentityApp.OpenSignIn)
    {
        ["Moderato:Identity:RoleSource:Kind"] = "Claims",
        ["Moderato:Identity:RoleSource:Schemes:0"] = BffDefaults.OpenIdConnectScheme,
        [$"{Mapping}:ClaimType"] = claimType,
        [$"{Mapping}:Value"] = value,
        [$"{Mapping}:Role"] = role,
    };
}
