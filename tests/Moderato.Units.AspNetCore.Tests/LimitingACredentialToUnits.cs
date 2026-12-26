using System.Net;

namespace Moderato.Units.AspNetCore.Tests;

public sealed class LimitingACredentialToUnits
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("core", "/w/core/where")]
    [InlineData("core", "/w/core/p/studio/where")]
    [InlineData("studio", "/w/core/p/studio/where")]
    [InlineData("labs,studio", "/w/core/p/studio/where")]
    public async Task A_unit_or_a_unit_below_one_of_its_units_works(string limitedTo, string address)
    {
        await using var app = await TestApp.StartAsync();
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add(TestApp.LimitedToUnitsHeader, limitedTo);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(TestApp.At(address), Cancellation)).StatusCode);
    }

    [Theory]
    [InlineData("studio", "/w/core/where")]
    [InlineData("labs", "/w/core/p/studio/where")]
    [InlineData("core", "/w/labs/where")]
    [InlineData("core", "/where")]
    public async Task A_unit_above_or_beside_them_or_no_unit_is_403(string limitedTo, string address)
    {
        await using var app = await TestApp.StartAsync();
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add(TestApp.LimitedToUnitsHeader, limitedTo);

        var response = await client.GetAsync(TestApp.At(address), Cancellation);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains(
            UnitProblemCodes.UnitNotAllowed,
            await response.Content.ReadAsStringAsync(Cancellation),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_credential_without_units_is_not_limited()
    {
        await using var app = await TestApp.StartAsync();

        Assert.Equal(
            HttpStatusCode.OK,
            (await app.CreateClient().GetAsync(TestApp.At("/where"), Cancellation)).StatusCode);
    }
}
