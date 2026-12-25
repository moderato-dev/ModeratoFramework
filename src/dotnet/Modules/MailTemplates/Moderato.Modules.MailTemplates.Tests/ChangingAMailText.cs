using System.Net;
using System.Text.Json.Nodes;
using Moderato.Modules.MailTemplates.Domain;
using Moderato.Modules.MailTemplates.Tests.Fixtures;
using Moderato.Testing.Integration;

namespace Moderato.Modules.MailTemplates.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ChangingAMailText(
    MailTemplatesDatabase database
) : IClassFixture<MailTemplatesDatabase>,
    IAsyncLifetime
{
    private const string Order = "/shop.order-placed/nl";
    private static readonly OrderPlaced Mail = new("42", "https://shop.test/42");

    public ValueTask InitializeAsync() => new(database.ClearAsync());

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task The_text_of_a_tenant_wins_over_that_of_the_platform_which_wins_over_the_original()
    {
        await using var app = await ShopApp.StartAsync(database.ConnectionString);

        Assert.Equal("Bestelling 42", (await app.RenderAsync(Mail, "nl", ShopApp.Acme)).Subject);
        await Changed(app.PlatformAdmin(), "Platform {{ number }}");
        Assert.Equal("Platform 42", (await app.RenderAsync(Mail, "nl", ShopApp.Acme)).Subject);
        await Changed(app.TenantAdmin(ShopApp.Acme), "Acme {{ number }}");

        Assert.Equal("Acme 42", (await app.RenderAsync(Mail, "nl", ShopApp.Acme)).Subject);
        Assert.Equal("Acme 42", (await app.RenderAsync(Mail, "nl-BE", ShopApp.Acme)).Subject);
        Assert.Equal("Platform 42", (await app.RenderAsync(Mail, "nl", ShopApp.Other)).Subject);
        Assert.Equal("Order 42", (await app.RenderAsync(Mail, "en", ShopApp.Acme)).Subject);
    }

    [Fact]
    public async Task The_admin_sees_the_text_in_use_the_original_and_the_fields()
    {
        await using var app = await ShopApp.StartAsync(database.ConnectionString);
        await Changed(app.PlatformAdmin(), "Platform {{ number }}");

        var text = await app.TenantAdmin(ShopApp.Acme).ReadAsync(Order);

        Assert.Equal("Order placed", (string?)text["name"]);
        Assert.Equal("Sent when a customer placed an order.", (string?)text["description"]);
        Assert.Equal("Platform {{ number }}", (string?)text["subject"]);
        Assert.Equal("Platform", (string?)text["origin"]);
        Assert.Equal("Bestelling {{ number }}", (string?)text["originalSubject"]);
        Assert.Equal(0, (long?)text["version"]);
        Assert.Equal(
            ["number", "link", "app"], text["fields"]!.AsArray().Select(f => (string?)f!["name"]).Take(3));
    }

    [Fact]
    public async Task Every_change_is_a_version_and_the_original_can_come_back()
    {
        await using var app = await ShopApp.StartAsync(database.ConnectionString);
        var admin = app.TenantAdmin(ShopApp.Acme);
        await Changed(admin, "One");
        await Changed(admin, "Two", version: 1);
        using var reset = await admin.ResetAsync(Order, 2);
        await reset.AssertStatusAsync(HttpStatusCode.NoContent);

        var versions = (await admin.ReadAsync($"{Order}/versions"))["items"]!.AsArray();
        var text = await admin.ReadAsync(Order);

        Assert.Equal([null, "Two", "One"], versions.Select(v => (string?)v!["subject"]));
        Assert.Equal((3, "Original"), ((long)text["version"]!, (string?)text["origin"]));
        Assert.Equal("Bestelling 42", (await app.RenderAsync(Mail, "nl", ShopApp.Acme)).Subject);
    }

    [Fact]
    public async Task Two_admins_that_change_the_same_version_do_not_overwrite_each_other()
    {
        await using var app = await ShopApp.StartAsync(database.ConnectionString);
        await Changed(app.PlatformAdmin(), "First");

        using var second = await app.PlatformAdmin().ChangeAsync(Order, "Second", "Body", 0);

        await second.AssertStatusAsync(HttpStatusCode.PreconditionFailed);
        Assert.Equal("First", (await app.RenderAsync(Mail, "nl", null)).Subject);
    }

    [Fact]
    public async Task Two_admins_that_save_at_the_same_moment_give_one_version()
    {
        await using var app = await ShopApp.StartAsync(database.ConnectionString);

        var saves = await Task.WhenAll(
            Enumerable.Range(0, 6).Select(i => app.PlatformAdmin().ChangeAsync(Order, $"Text {i}", "Body", 0)));

        Assert.Single(saves, save => save.StatusCode == HttpStatusCode.NoContent);
        Assert.All(
            saves.Where(save => save.StatusCode != HttpStatusCode.NoContent),
            save => Assert.True(save.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.PreconditionFailed));
        foreach (var save in saves)
            save.Dispose();
    }

    [Theory]
    [InlineData("{{ nummer }}", "ok", "subject", "mail-templates.text-unknown-field")]
    [InlineData("ok", "<b>Hi</b>", "body", "mail-templates.text-html")]
    [InlineData("ok", "[x](javascript:alert(1))", "body", "mail-templates.text-link")]
    [InlineData("ok", "{{ number", "body", "mail-templates.text-syntax")]
    [InlineData("ok", "{{ 1 | format_number: 'D900000000' }}", "body", "mail-templates.text-too-long")]
    public async Task A_text_that_cannot_be_used_is_refused_at_its_field(
        string subject,
        string body,
        string field,
        string code)
    {
        await using var app = await ShopApp.StartAsync(database.ConnectionString);

        using var response = await app.TenantAdmin(ShopApp.Acme).ChangeAsync(Order, subject, body, 0);

        await response.AssertStatusAsync(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<JsonNode>(TestContext.Current.CancellationToken);
        Assert.NotNull(problem!["errors"]![field]);
        Assert.Contains(code, problem.ToJsonString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_admin_only_changes_the_mails_the_app_chose_for_him()
    {
        await using var app = await ShopApp.StartAsync(database.ConnectionString);
        var platform = app.PlatformAdmin();
        var tenant = app.TenantAdmin(ShopApp.Acme);

        var all = (await platform.ReadAsync())["mails"]!.AsArray();
        var own = (await tenant.ReadAsync())["mails"]!.AsArray();
        using var hidden = await tenant.GetAsync("/shop.invoice/nl");
        using var hiddenChange = await tenant.ChangeAsync("/shop.invoice/nl", "Mine", "Body", 0);
        using var hiddenReset = await tenant.ResetAsync("/shop.invoice/nl", 0);
        using var hiddenPreview = await tenant.TryAsync("/shop.invoice/nl/preview", "Mine", "Body");
        using var hiddenTest = await tenant.TryAsync("/shop.invoice/nl/test-mail", "Mine", "Body");
        using var nobody = await platform.ChangeAsync("/shop.security-notice/nl", "Mine", "Body", 0);
        using var language = await platform.GetAsync("/shop.invoice/fr");

        Assert.Equal(
            [("shop.invoice", true), ("shop.order-placed", true), ("shop.security-notice", false)],
            all.Select(mail => ((string)mail!["mailType"]!, (bool)mail["canEdit"]!)));
        Assert.Equal("shop.invoice", (string?)all[0]!["name"]);
        Assert.Equal(["shop.order-placed"], own.Select(mail => (string?)mail!["mailType"]));
        await hidden.AssertStatusAsync(HttpStatusCode.NotFound);
        await hiddenChange.AssertStatusAsync(HttpStatusCode.NotFound);
        await hiddenReset.AssertStatusAsync(HttpStatusCode.NotFound);
        await hiddenPreview.AssertStatusAsync(HttpStatusCode.NotFound);
        await hiddenTest.AssertStatusAsync(HttpStatusCode.NotFound);
        await nobody.AssertStatusAsync(HttpStatusCode.UnprocessableEntity);
        await language.AssertStatusAsync(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_tenant_admin_does_not_reach_the_texts_of_the_platform()
    {
        await using var app = await ShopApp.StartAsync(database.ConnectionString);

        using var response = await app.PlatformAdmin(MailTemplatesPermissions.ManageTenant).GetAsync();

        await response.AssertStatusAsync(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_text_does_not_count_any_more_when_the_app_takes_the_choice_back()
    {
        await using (var app = await ShopApp.StartAsync(database.ConnectionString))
            await Changed(app.TenantAdmin(ShopApp.Acme), "Acme");

        await using var later = await ShopApp.StartAsync(
            database.ConnectionString,
            texts => texts.OthersEditableBy(MailTextEditors.PlatformAdmin));

        Assert.Equal("Bestelling 42", (await later.RenderAsync(Mail, "nl", ShopApp.Acme)).Subject);
    }

    [Fact]
    public async Task The_audit_log_tells_who_changed_which_text_but_not_the_text()
    {
        await using var app = await ShopApp.StartAsync(database.ConnectionString);
        await Changed(app.PlatformAdmin(), "A secret plan");

        var record = Assert.Single(await app.AuditOfAsync("shop.order-placed/nl"));

        Assert.StartsWith($"audit.mail-templates.text-changed {ShopApp.Admin}", record, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", record, StringComparison.Ordinal);
    }

    private static async Task Changed(MailAdmin admin, string subject, long version = 0)
    {
        using var response = await admin.ChangeAsync(Order, subject, "Hello {{ recipient.displayName }}", version);
        await response.AssertStatusAsync(HttpStatusCode.NoContent);
    }
}
