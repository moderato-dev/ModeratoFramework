using System.Net;
using System.Text.Json;

namespace Moderato.Modules.AuthorizationServer.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class MakingAPersonalKeyOnTheAccountPage(
    AuthorizationServerDatabase database
) : IClassFixture<AuthorizationServerDatabase>
{
    private const string Keys = "/api/moderato/authorization-server/account/personal-keys";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_form_offers_the_groups_the_app_allows_and_no_units_without_units()
    {
        await using var app = await StartAsync();
        using var browser = await app.SignInAsync("mila");

        using var response = await browser.FetchAsync($"{Keys}/options");
        var options = await response.JsonAsync();

        Assert.Equal([ConnectApp.Read], options.GetProperty("permissionGroups").EnumerateArray().Select(Text));
        Assert.True(options.GetProperty("maximumLifetimeDays").GetInt32() > 0);
        Assert.Empty(options.GetProperty("units").EnumerateArray());
    }

    [Fact]
    public async Task A_user_makes_a_key_that_is_listed_and_shows_its_secret_once()
    {
        await using var app = await StartAsync();
        using var browser = await app.SignInAsync("noor");

        using var created = await browser.SendJsonAsync(HttpMethod.Post, Keys, NewKey("Factory", app));
        var key = await created.JsonAsync();

        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        Assert.StartsWith("mod_pk_", key.GetProperty("secret").GetString(), StringComparison.Ordinal);
        using var listed = await browser.FetchAsync(Keys);
        var body = await listed.Content.ReadAsStringAsync(Cancel);
        Assert.Contains("Factory", body, StringComparison.Ordinal);
        Assert.DoesNotContain(key.GetProperty("secret").GetString()!, body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_key_with_a_group_that_is_not_allowed_is_refused_with_a_validation_problem()
    {
        await using var app = await StartAsync();
        using var browser = await app.SignInAsync("odin");

        using var refused = await browser.SendJsonAsync(
            HttpMethod.Post,
            Keys,
            new { name = "Bad", expiresAt = app.App.Time.GetUtcNow().AddDays(1), permissionGroups = new[] { "nope" } });

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
    }

    [Fact]
    public async Task A_key_limited_to_units_is_refused_when_the_app_has_no_units()
    {
        await using var app = await StartAsync();
        using var browser = await app.SignInAsync("pia");

        using var refused = await browser.SendJsonAsync(
            HttpMethod.Post,
            Keys,
            new
            {
                name = "Units",
                expiresAt = app.App.Time.GetUtcNow().AddDays(1),
                permissionGroups = new[] { ConnectApp.Read },
                unitIds = new[] { Guid.CreateVersion7() },
            });

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
    }

    [Fact]
    public async Task A_duplicate_is_a_new_key_with_a_new_secret_and_the_old_one_keeps_working()
    {
        await using var app = await StartAsync();
        using var browser = await app.SignInAsync("quin");
        using var first = await browser.SendJsonAsync(HttpMethod.Post, Keys, NewKey("Factory", app));
        var original = await first.JsonAsync();

        using var copy = await browser.SendJsonAsync(
            HttpMethod.Post,
            $"{Keys}/{original.GetProperty("personalKeyId").GetGuid()}/duplicate",
            new { expiresAt = app.App.Time.GetUtcNow().AddDays(2) });
        var duplicate = await copy.JsonAsync();

        Assert.Equal(HttpStatusCode.OK, copy.StatusCode);
        Assert.NotEqual(original.GetProperty("secret").GetString(), duplicate.GetProperty("secret").GetString());
        Assert.Equal("Factory", duplicate.GetProperty("name").GetString());
        using var listed = await browser.FetchAsync(Keys);
        Assert.Equal(2, (await listed.JsonAsync()).GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task Nobody_duplicates_the_key_of_another_user()
    {
        await using var app = await StartAsync();
        using var owner = await app.SignInAsync("rae");
        using var other = await app.SignInAsync("sam");
        using var made = await owner.SendJsonAsync(HttpMethod.Post, Keys, NewKey("Private", app));
        var id = (await made.JsonAsync()).GetProperty("personalKeyId").GetGuid();

        using var copy = await other.SendJsonAsync(
            HttpMethod.Post,
            $"{Keys}/{id}/duplicate",
            new { expiresAt = app.App.Time.GetUtcNow().AddDays(2) });

        Assert.Equal(HttpStatusCode.NotFound, copy.StatusCode);
    }

    private static object NewKey(string name, ConnectApp app) => new
    {
        name,
        expiresAt = app.App.Time.GetUtcNow().AddDays(1),
        permissionGroups = new[] { ConnectApp.Read },
    };

    private static string? Text(JsonElement element) => element.GetString();

    private Task<ConnectApp> StartAsync() =>
        ConnectApp.StartAsync(
            database,
            server: module => module.AllowPersonalKeys(ConnectApp.Read),
            isMultiTenant: true);
}
