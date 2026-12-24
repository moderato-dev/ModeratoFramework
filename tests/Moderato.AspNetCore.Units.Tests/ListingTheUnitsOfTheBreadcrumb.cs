using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Units.Abstractions;

namespace Moderato.AspNetCore.Units.Tests;

public sealed class ListingTheUnitsOfTheBreadcrumb
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static async Task<string[]> NamesAsync(HttpClient client, string address)
    {
        var options = await client.GetFromJsonAsync<JsonElement>(address, Cancellation);
        return [.. options.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("name").GetString()!)];
    }

    [Fact]
    public async Task Shows_the_units_of_the_path_highest_first()
    {
        await using var app = await TestApp.StartAsync();

        var current = await app.CreateClient().GetFromJsonAsync<JsonElement>(
            "/w/core/p/website/api/moderato/units/current",
            Cancellation);

        Assert.Equal(
            [("workspace", "core", "Core", false), ("project", "website", "Website", true)],
            current.GetProperty("levels").EnumerateArray().Select(level => (
                level.GetProperty("unitType").GetString(),
                level.GetProperty("slug").GetString(),
                level.GetProperty("name").GetString(),
                level.GetProperty("isArchived").GetBoolean())));
    }

    [Theory]
    [InlineData("/w/core/api/moderato/units/options?unitType=workspace", "Core,Labs")]
    [InlineData("/w/core/api/moderato/units/options?unitType=workspace&search=LAB", "Labs")]
    [InlineData("/w/core/p/studio/api/moderato/units/options?unitType=project", "Stúdio")]
    [InlineData("/w/core/p/studio/api/moderato/units/options?unitType=project&search=stud", "Stúdio")]
    public async Task Lists_the_units_next_to_a_level_without_the_archived_ones(string address, string expected)
    {
        await using var app = await TestApp.StartAsync();

        Assert.Equal(expected.Split(','), await NamesAsync(app.CreateClient(), address));
    }

    [Fact]
    public async Task Lists_only_what_the_user_may_see()
    {
        await using var app = await TestApp.StartAsync(services: services => services.AddScoped<IUnitAccess>(
            provider => new OnLabs(provider.GetRequiredService<IUnitTree>())));
        var client = app.CreateClient();

        Assert.Equal(["Labs"], await NamesAsync(client, "/api/moderato/units/options?unitType=workspace"));
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.GetAsync(TestApp.At("/w/core/api/moderato/units/current"), Cancellation)).StatusCode);
    }

    [Theory]
    [InlineData("/api/moderato/units/options?unitType=project")]
    [InlineData("/w/core/api/moderato/units/options?unitType=planet")]
    public async Task A_list_that_does_not_exist_is_404(string address)
    {
        await using var app = await TestApp.StartAsync();

        Assert.Equal(
            HttpStatusCode.NotFound,
            (await app.CreateClient().GetAsync(TestApp.At(address), Cancellation)).StatusCode);
    }

    private sealed class OnLabs(
        IUnitTree tree
    ) : IUnitAccess
    {
        public ValueTask<VisibleUnits> GetAsync(string permission, CancellationToken cancellationToken) =>
            ValueTask.FromResult(VisibleUnits.Of(tree.GetNow(), [TestApp.Labs]));
    }
}
