using System.Net;
using System.Text.Json.Nodes;
using Moderato.Modules.MailTemplates.Tests.Fixtures;
using Moderato.Testing.Integration;

namespace Moderato.Modules.MailTemplates.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class TryingAMailText(
    MailTemplatesDatabase database
) : IClassFixture<MailTemplatesDatabase>
{
    private const string Order = "/shop.order-placed/en";

    [Fact]
    public async Task The_preview_shows_the_unsaved_text_with_sample_data()
    {
        await using var app = await ShopApp.StartAsync(database.ConnectionString);
        var admin = app.PlatformAdmin();

        using var response = await admin.TryAsync(
            $"{Order}/preview", "Order {{ number }}", "Hello **{{ recipient.displayName }}**");

        await response.AssertStatusAsync(HttpStatusCode.OK);
        var preview = await response.Content.ReadFromJsonAsync<JsonNode>(TestContext.Current.CancellationToken);
        Assert.Equal("Order Number", (string?)preview!["subject"]);
        Assert.Contains("<strong>Ada</strong>", (string?)preview["html"], StringComparison.Ordinal);
        Assert.Contains("Hello Ada", (string?)preview["text"], StringComparison.Ordinal);
        Assert.Equal(0, (long?)(await admin.ReadAsync(Order))["version"]);
    }

    [Fact]
    public async Task A_test_mail_goes_to_the_admin_who_asks_with_the_unsaved_text()
    {
        await using var app = await ShopApp.StartAsync(database.ConnectionString);

        using var response = await app.PlatformAdmin().TryAsync($"{Order}/test-mail", "New {{ number }}", "Draft");
        await response.AssertStatusAsync(HttpStatusCode.NoContent);
        await app.RelayAsync();
        var mail = await app.Sent.First;

        Assert.Equal(("ada@shop.test", "[Test] New Number"), (mail.To, mail.Subject));
        Assert.Contains("Draft", mail.Html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/preview")]
    [InlineData("/test-mail")]
    public async Task A_text_that_becomes_too_long_is_a_problem_of_its_field(string action)
    {
        await using var app = await ShopApp.StartAsync(database.ConnectionString);

        using var response = await app.PlatformAdmin().TryAsync(
            Order + action, "Order", "{{ 1 | format_number: 'D900000000' }}");

        await response.AssertStatusAsync(HttpStatusCode.BadRequest);
        Assert.Contains(
            "becomes too long",
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Without_an_own_address_there_is_no_test_mail()
    {
        await using var app = await ShopApp.StartAsync(database.ConnectionString, email: null);

        using var response = await app.PlatformAdmin().TryAsync($"{Order}/test-mail", "New", "Draft");

        await response.AssertStatusAsync(HttpStatusCode.UnprocessableEntity);
    }
}
