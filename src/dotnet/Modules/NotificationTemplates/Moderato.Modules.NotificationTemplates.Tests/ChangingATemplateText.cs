using System.Net;
using System.Text.Json.Nodes;
using Moderato.Modules.NotificationTemplates.Domain;
using Moderato.Modules.NotificationTemplates.Tests.Fixtures;
using Moderato.Notifications;
using Moderato.Testing.Integration;

namespace Moderato.Modules.NotificationTemplates.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ChangingATemplateText(
    NotificationTemplatesDatabase database
) : IClassFixture<NotificationTemplatesDatabase>,
    IAsyncLifetime
{
    private const string Type = "shop.ticket-assigned";
    private const string Mail = $"/{Type}/mail/nl";

    public ValueTask InitializeAsync() => new(database.ClearAsync());

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task The_text_of_a_tenant_wins_over_that_of_the_platform_which_wins_the_original()
    {
        await using var app = await ShopApp.StartAsync(database.ConnectionString);

        Assert.Null(await app.TextInUseAsync(Type, "mail", "nl", ShopApp.Acme));
        await Changed(app.PlatformAdmin(), "Platform {{ ticket }}");
        Assert.Equal("Platform {{ ticket }}", (await app.TextInUseAsync(Type, "mail", "nl", ShopApp.Acme))!.Title);
        await Changed(app.TenantAdmin(ShopApp.Acme), "Acme {{ ticket }}");

        Assert.Equal("Acme {{ ticket }}", (await app.TextInUseAsync(Type, "mail", "nl", ShopApp.Acme))!.Title);
        Assert.Equal("Acme {{ ticket }}", (await app.TextInUseAsync(Type, "mail", "nl-BE", ShopApp.Acme))!.Title);
        Assert.Equal("Platform {{ ticket }}", (await app.TextInUseAsync(Type, "mail", "nl", ShopApp.Other))!.Title);
        Assert.Null(await app.TextInUseAsync(Type, "mail", "en", ShopApp.Acme));
        Assert.Null(await app.TextInUseAsync(Type, "inbox", "nl", ShopApp.Acme));
    }

    [Fact]
    public async Task The_admin_sees_the_text_in_use_the_original_and_the_fields()
    {
        await using var app = await ShopApp.StartAsync(database.ConnectionString);
        await Changed(app.PlatformAdmin(), "Platform {{ ticket }}");

        var text = await app.TenantAdmin(ShopApp.Acme).ReadAsync(Mail);

        Assert.Equal("Ticket assigned", (string?)text["name"]);
        Assert.Equal("A ticket is assigned to you.", (string?)text["description"]);
        Assert.Equal("Platform {{ ticket }}", (string?)text["title"]);
        Assert.Equal("Platform", (string?)text["origin"]);
        Assert.Equal("Ticket [ticket] toegewezen", (string?)text["originalTitle"]);
        Assert.Equal("[assignee] is aan de slag.", (string?)text["originalBody"]);
        Assert.Equal(["inbox", "mail"], text["channels"]!.AsArray().Select(c => (string?)c));
        Assert.Equal(0, (long?)text["version"]);
        Assert.Equal(["assignee", "ticket"], text["fields"]!.AsArray().Select(f => (string?)f!["name"]));
    }

    [Fact]
    public async Task The_list_shows_per_type_and_channel_the_languages_with_a_changed_text()
    {
        await using var app = await ShopApp.StartAsync(database.ConnectionString);
        await Changed(app.PlatformAdmin(), "Platform");

        var list = await app.PlatformAdmin().ReadAsync();

        var ticket = list["types"]!.AsArray().Single(t => (string?)t!["typeKey"] == Type)!;
        var channels = ticket["channels"]!.AsArray().ToDictionary(
            c => (string)c!["channel"]!,
            c => c!["changedLanguages"]!.AsArray().Select(l => (string?)l).ToArray());
        Assert.Equal(["nl"], channels["mail"]);
        Assert.Empty(channels["inbox"]);
        Assert.Equal(["en", "nl"], list["languages"]!.AsArray().Select(l => (string?)l));
    }

    [Fact]
    public async Task Every_change_is_a_version_and_the_original_can_come_back()
    {
        await using var app = await ShopApp.StartAsync(database.ConnectionString);
        var admin = app.TenantAdmin(ShopApp.Acme);
        await Changed(admin, "One");
        await Changed(admin, "Two", version: 1);
        using var reset = await admin.ResetAsync(Mail, 2);
        await reset.AssertStatusAsync(HttpStatusCode.NoContent);

        var versions = (await admin.ReadAsync($"{Mail}/versions"))["items"]!.AsArray();
        var text = await admin.ReadAsync(Mail);

        Assert.Equal([null, "Two", "One"], versions.Select(v => (string?)v!["title"]));
        Assert.Equal((3, "Original"), ((long)text["version"]!, (string?)text["origin"]));
        Assert.Null(await app.TextInUseAsync(Type, "mail", "nl", ShopApp.Acme));
    }

    [Fact]
    public async Task Two_admins_that_change_the_same_version_do_not_overwrite_each_other()
    {
        await using var app = await ShopApp.StartAsync(database.ConnectionString);
        await Changed(app.PlatformAdmin(), "First");

        using var second = await app.PlatformAdmin().ChangeAsync(Mail, "Second", "Body", 0);

        await second.AssertStatusAsync(HttpStatusCode.PreconditionFailed);
        Assert.Equal("First", (await app.TextInUseAsync(Type, "mail", "nl", null))!.Title);
    }

    [Theory]
    [InlineData("{{ nummer }}", "ok", "title", "notification-templates.text-unknown-field")]
    [InlineData("ok", "<b>Hi</b>", "body", "notification-templates.text-html")]
    [InlineData("ok", "{{ ticket", "body", "notification-templates.text-syntax")]
    [InlineData("One\nTwo", "ok", "title", "notification-templates.text-multiline")]
    public async Task A_text_that_cannot_be_used_is_refused_at_its_field(
        string title,
        string body,
        string field,
        string code)
    {
        await using var app = await ShopApp.StartAsync(database.ConnectionString);

        using var change = await app.PlatformAdmin().ChangeAsync(Mail, title, body, 0);
        using var preview = await app.PlatformAdmin().TryAsync($"{Mail}/preview", title, body);

        foreach (var response in new[] { change, preview })
        {
            await response.AssertStatusAsync(HttpStatusCode.BadRequest);
            var problem = (await response.Content.ReadFromJsonAsync<JsonNode>(TestContext.Current.CancellationToken))!;
            Assert.NotNull(problem["errors"]![field]);
            Assert.Contains(code, problem.ToJsonString(), StringComparison.Ordinal);
        }

        Assert.Null(await app.TextInUseAsync(Type, "mail", "nl", null));
    }

    [Fact]
    public async Task The_preview_fills_the_fields_with_sample_values_and_saves_nothing()
    {
        await using var app = await ShopApp.StartAsync(database.ConnectionString);

        using var response = await app.PlatformAdmin()
            .TryAsync($"{Mail}/preview", "Ticket {{ ticket }}", "{{ assignee }} is on it");

        await response.AssertStatusAsync(HttpStatusCode.OK);
        var preview = (await response.Content.ReadFromJsonAsync<JsonNode>(TestContext.Current.CancellationToken))!;
        Assert.Equal("Ticket [ticket]", (string?)preview["title"]);
        Assert.Equal("[assignee] is on it", (string?)preview["body"]);
        Assert.Null(await app.TextInUseAsync(Type, "mail", "nl", null));
    }

    [Fact]
    public async Task An_admin_only_changes_the_types_the_app_chose_for_him()
    {
        await using var app = await ShopApp.StartAsync(database.ConnectionString);
        var platform = app.PlatformAdmin();
        var tenant = app.TenantAdmin(ShopApp.Acme);

        var all = (await platform.ReadAsync())["types"]!.AsArray();
        var own = (await tenant.ReadAsync())["types"]!.AsArray();
        using var hidden = await tenant.GetAsync("/shop.invoice/mail/nl");
        using var hiddenChange = await tenant.ChangeAsync("/shop.invoice/inbox/nl", "Mine", "Body", 0);
        using var nobody = await platform.ChangeAsync("/shop.security-notice/inbox/nl", "Mine", "Body", 0);
        using var language = await platform.GetAsync("/shop.invoice/inbox/fr");

        Assert.Equal(
            [("shop.invoice", true), ("shop.security-notice", false), ("shop.ticket-assigned", true)],
            all.Select(type => ((string)type!["typeKey"]!, (bool)type["canEdit"]!)));
        Assert.Equal(["shop.ticket-assigned"], own.Select(type => (string?)type!["typeKey"]));
        await hidden.AssertStatusAsync(HttpStatusCode.NotFound);
        await hiddenChange.AssertStatusAsync(HttpStatusCode.NotFound);
        await nobody.AssertStatusAsync(HttpStatusCode.UnprocessableEntity);
        await language.AssertStatusAsync(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_tenant_admin_does_not_reach_the_texts_of_the_platform()
    {
        await using var app = await ShopApp.StartAsync(database.ConnectionString);

        using var response = await app.PlatformAdmin(NotificationTemplatesPermissions.ManageTenant).GetAsync();

        await response.AssertStatusAsync(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_text_does_not_count_any_more_when_the_app_takes_the_choice_back()
    {
        await using (var app = await ShopApp.StartAsync(database.ConnectionString))
            await Changed(app.TenantAdmin(ShopApp.Acme), "Acme");

        await using var later = await ShopApp.StartAsync(
            database.ConnectionString,
            texts => texts.OthersEditableBy(TemplateTextEditors.PlatformAdmin));

        Assert.Null(await later.TextInUseAsync(Type, "mail", "nl", ShopApp.Acme));
    }

    [Fact]
    public async Task The_audit_log_tells_who_changed_which_text_but_not_the_text()
    {
        await using var app = await ShopApp.StartAsync(database.ConnectionString);
        await Changed(app.PlatformAdmin(), "A secret plan");

        var record = Assert.Single(await app.AuditOfAsync($"{Type}/mail/nl"));

        Assert.StartsWith(
            $"audit.notification-templates.text-changed {ShopApp.Admin}", record, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", record, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_channel_the_type_does_not_use_does_not_exist()
    {
        await using var app = await ShopApp.StartAsync(database.ConnectionString);

        using var read = await app.PlatformAdmin().GetAsync($"/{Type}/push/nl");

        await read.AssertStatusAsync(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_notification_is_dispatched_with_the_text_of_the_admin()
    {
        await using var app = await ShopApp.StartAsync(database.ConnectionString);
        await Changed(app.PlatformAdmin(), "Nieuw {{ ticket }}");

        var text = (await app.TextInUseAsync(Type, "mail", "nl", ShopApp.Acme))!;
        var values = NotificationTextRules.ValuesOf(new TicketAssigned("T-9", "Ada"), "nl");

        Assert.Equal("Nieuw T-9", NotificationTextRules.Render(text.Title, values));
    }

    private static async Task Changed(TemplateAdmin admin, string title, long version = 0)
    {
        using var response = await admin.ChangeAsync(Mail, title, "Body", version);
        await response.AssertStatusAsync(HttpStatusCode.NoContent);
    }
}
