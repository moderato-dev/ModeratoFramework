using Microsoft.Extensions.DependencyInjection;
using Moderato.Mail.Abstractions;

namespace Moderato.Mail.Templates.Tests;

public sealed class WritingMarkdownMails
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task It_fills_the_placeholders_and_puts_the_html_in_the_layout()
    {
        var mail = await RenderAsync(new Welcome("Tim", "https://app.test/start"));

        Assert.Equal("Welcome Tim to Test App", mail.Subject);
        Assert.Contains("Hello <strong>Tim</strong>", mail.Html, StringComparison.Ordinal);
        Assert.Contains("<!DOCTYPE html>", mail.Html, StringComparison.Ordinal);
        Assert.Contains("Test App", mail.Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_plain_text_comes_from_the_same_markdown()
    {
        var mail = await RenderAsync(new Welcome("Tim", "https://app.test/start"));

        Assert.Contains("Hello Tim", mail.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("**", mail.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("<", mail.Text, StringComparison.Ordinal);
        Assert.EndsWith("Test App\n", mail.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_value_can_never_be_html_or_markdown()
    {
        var mail = await RenderAsync(new Welcome("<script>alert(1)</script> **bold** [click](https://evil.test)", "x"));

        Assert.DoesNotContain("<script>", mail.Html, StringComparison.Ordinal);
        Assert.DoesNotContain("<strong>bold", mail.Html, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"https://evil.test", mail.Html, StringComparison.Ordinal);
        Assert.Contains("&lt;script&gt;", mail.Html, StringComparison.Ordinal);
        Assert.Contains("**bold** [click](https://evil.test)", mail.Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("{{ list }}")]
    [InlineData("{{ objects }}")]
    [InlineData("{{ nested }}")]
    [InlineData("{{ codes }}")]
    [InlineData("{{ v | escape }}")]
    [InlineData("{{ v | escape_once }}")]
    [InlineData("{{ v | raw }}")]
    [InlineData("{{ v | split: '|' }}")]
    [InlineData("{{ list | reverse }}")]
    [InlineData("{{ list | sort }}")]
    [InlineData("{{ list | uniq }}")]
    [InlineData("{{ list | compact }}")]
    [InlineData("{{ list | concat: objects }}")]
    [InlineData("{{ list | first | raw }}")]
    [InlineData("{{ list | slice: 0 }}")]
    [InlineData("{{ codes | map: 'value' }}")]
    [InlineData("{% assign a = list | sort %}{{ a }}")]
    [InlineData("{% capture c %}{{ list }}{% endcapture %}{{ c }}")]
    [InlineData("{% capture c %}{{ v }}{% endcapture %}{{ c | remove: '\\\\' }}")]
    [InlineData("{% for i in nested %}{% if true %}{{ i }}{% endif %}{% endfor %}")]
    [InlineData("{% unless false %}{% case 1 %}{% when 1 %}{{ list }}{% endcase %}{% endunless %}")]
    [InlineData("{% if false %}{% elsif true %}{{ list }}{% endif %}")]
    [InlineData("{% if false %}{% else %}{{ list }}{% endif %}")]
    [InlineData("{% ifchanged %}{{ list }}{% endifchanged %}")]
    [InlineData("{% tablerow i in list %}{{ list }}{% endtablerow %}")]
    [InlineData("{% echo list %}")]
    public async Task Every_output_is_escaped_whatever_its_type_or_filter(string placeholder)
    {
        var mail = await RenderAsync(new Evil(placeholder));

        Assert.DoesNotContain("<a ", mail.Html, StringComparison.Ordinal);
        Assert.Contains("[x](https://evil.test)", mail.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_captured_block_keeps_the_markdown_of_the_author()
    {
        var mail = await RenderAsync(new Evil("{% capture c %}**Hi** {{ v }}{% endcapture %}{{ c }}"));

        Assert.Contains("<strong>Hi</strong>", mail.Html, StringComparison.Ordinal);
        Assert.DoesNotContain("<a ", mail.Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_list_still_works_as_a_list()
    {
        var mail = await RenderAsync(new Evil(
            "{% if letters contains 'b' %}FOUND{% endif %} "
            + "{{ letters | slice: 1, 2 | join: '+' }} {{ letters.size }}"));

        Assert.Contains("FOUND b+c 3", mail.Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("{% cycle v, v %}")]
    [InlineData("{% liquid\n echo v %}")]
    [InlineData("{% render 'secret' %}")]
    public async Task A_tag_outside_the_sandbox_does_not_parse(string source)
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => RenderAsync(new Evil(source)));
    }

    [Fact]
    public async Task Html_the_author_writes_in_the_markdown_is_not_passed_on()
    {
        var mail = await RenderAsync(new Raw("Hi <img src=x onerror=alert(1)>\n\n<div>block</div>"));

        Assert.DoesNotContain("<img", mail.Html, StringComparison.Ordinal);
        Assert.DoesNotContain("<div>block", mail.Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_link_to_a_script_is_removed()
    {
        var mail = await RenderAsync(new Raw("[x](javascript:alert(1)) and [ok](https://app.test/a)"));

        Assert.DoesNotContain("javascript:", mail.Html, StringComparison.Ordinal);
        Assert.Contains("href=\"https://app.test/a\"", mail.Html, StringComparison.Ordinal);
        Assert.Contains("ok (https://app.test/a)", mail.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_strongly_typed_value_and_a_uri_are_never_markdown_either()
    {
        const string evil = "[x](https://evil.test)";
        var mail = await RenderAsync(new Typed("ok", new Code(evil), new Uri("https://a.test/?q=" + evil)));

        Assert.DoesNotContain("href=\"https://evil.test", mail.Html, StringComparison.Ordinal);
        Assert.DoesNotContain("<a ", mail.Html, StringComparison.Ordinal);
        Assert.Contains("[x](https://evil.test)", mail.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_comparison_in_the_template_sees_the_real_value_not_an_escaped_one()
    {
        var mail = await RenderAsync(new Typed("in-progress", new Code("c"), new Uri("https://a.test")));

        Assert.Contains("RUNNING", mail.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("OTHER", mail.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_autolink_to_a_script_is_removed_and_a_safe_one_stays_in_the_plain_text()
    {
        var mail = await RenderAsync(new Raw("<javascript:alert(1)> and <https://a.test/x> and <tim@a.test>"));

        Assert.DoesNotContain("javascript:", mail.Html, StringComparison.Ordinal);
        Assert.Contains("href=\"https://a.test/x\"", mail.Html, StringComparison.Ordinal);
        Assert.Contains("https://a.test/x", mail.Text, StringComparison.Ordinal);
        Assert.Contains("mailto:tim@a.test", mail.Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_own_layout_still_gets_the_colours_of_the_options_and_the_tenant()
    {
        var tenant = new MailTenant(Guid.NewGuid(), "Acme", "acme")
        {
            Branding = new Dictionary<string, string> { ["color"] = "#112233" },
        };
        var body = new Raw("::: button\n[Go](https://app.test)\n:::\n\n::: box\nHi\n:::");

        var plain = await RenderAsync(body, extra: s => s.AddSingleton<IMailLayout, OwnLayout>()
            .Configure<MailLayoutOptions>(o => o.BoxColor = "#abcdef"));
        var branded = await RenderAsync(body, tenant, s => s.AddSingleton<IMailLayout, OwnLayout>());

        Assert.Contains("background:#abcdef", plain.Html, StringComparison.Ordinal);
        Assert.Contains("background:#112233", branded.Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_default_layout_is_as_wide_as_the_screen_up_to_600_pixels_without_a_media_query()
    {
        var mail = await RenderAsync(new Raw("Hi\n\n![Plan](https://app.test/plan.png)"));
        var outsideOutlook = System.Text.RegularExpressions.Regex.Replace(
            mail.Html!,
            "<!--\\[if mso\\]>.*?<!\\[endif\\]-->",
            "",
            System.Text.RegularExpressions.RegexOptions.None,
            TimeSpan.FromSeconds(1));

        Assert.Contains("width:100%;max-width:600px", outsideOutlook, StringComparison.Ordinal);
        Assert.DoesNotContain("width=\"600\"", outsideOutlook, StringComparison.Ordinal);
        Assert.Contains("width=\"600\"", mail.Html, StringComparison.Ordinal);
        Assert.Contains("name=\"viewport\"", mail.Html, StringComparison.Ordinal);
        Assert.Contains("<img style=\"max-width:100%", mail.Html, StringComparison.Ordinal);
        Assert.DoesNotContain("@media", mail.Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_subject_is_one_line()
    {
        var mail = await RenderAsync(new Welcome("Tim\r\nBcc: evil@x.test", "x"));

        Assert.DoesNotContain('\n', mail.Subject);
        Assert.DoesNotContain('\r', mail.Subject);
    }

    [Fact]
    public async Task Members_outside_the_model_and_context_are_not_readable()
    {
        var mail = await RenderAsync(new Raw("[{{ app.url.host }}] [{{ recipient.displayName | size }}]"));

        Assert.Contains("[]", mail.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_template_cannot_include_another_template()
    {
        var failure = await Assert.ThrowsAnyAsync<Exception>(
            () => RenderAsync(new Raw("{% include 'secret' %}")));

        Assert.DoesNotContain("secret content", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_building_blocks_are_a_button_a_box_and_a_table_of_details()
    {
        var mail = await RenderAsync(new Raw(
            "::: button\n[Open]({{ link }})\n:::\n\n::: box\nCode **1234**\n:::\n\n"
            + "::: details\n| Item | Qty |\n|-|-|\n| Coffee | 2 |\n:::\n", "https://app.test/o"));

        Assert.Contains("background:#2563eb", mail.Html, StringComparison.Ordinal);
        Assert.Contains("href=\"https://app.test/o\"", mail.Html, StringComparison.Ordinal);
        Assert.Contains("border-left:4px solid #2563eb", mail.Html, StringComparison.Ordinal);
        Assert.Contains("<strong>1234</strong>", mail.Html, StringComparison.Ordinal);
        Assert.Contains("<th align=\"left\"", mail.Html, StringComparison.Ordinal);
        Assert.Contains("Open: https://app.test/o", mail.Text, StringComparison.Ordinal);
        Assert.Contains("Item | Qty", mail.Text, StringComparison.Ordinal);
        Assert.Contains("Coffee | 2", mail.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_colours_come_from_the_layout_and_a_tenant_may_set_the_brand_colour()
    {
        var tenant = new MailTenant(Guid.NewGuid(), "Acme", "acme")
        {
            Branding = new Dictionary<string, string> { ["color"] = "#112233", ["logo"] = "https://cdn.test/a.png" },
        };
        var mail = await RenderAsync(new Raw("::: button\n[Go](https://app.test)\n:::"), tenant: tenant);

        Assert.Contains("background:#112233", mail.Html, StringComparison.Ordinal);
        Assert.Contains("src=\"https://cdn.test/a.png\"", mail.Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_tenant_colour_that_is_not_a_hex_colour_is_ignored()
    {
        var tenant = new MailTenant(Guid.NewGuid(), "Acme", "acme")
        {
            Branding = new Dictionary<string, string> { ["color"] = "red;background:url(x)" },
        };
        var mail = await RenderAsync(new Raw("::: button\n[Go](https://app.test)\n:::"), tenant: tenant);

        Assert.DoesNotContain("url(x)", mail.Html, StringComparison.Ordinal);
        Assert.Contains("background:#2563eb", mail.Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Only_a_notification_links_to_the_notification_preferences()
    {
        var notification = await RenderAsync(new Digest());
        var transactional = await RenderAsync(new Welcome("Tim", "x"));

        Assert.Contains("https://app.test/account/notifications", notification.Html, StringComparison.Ordinal);
        Assert.Contains("https://app.test/account/notifications", notification.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("account/notifications", transactional.Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_notification_has_no_link_to_the_preferences_in_an_app_without_that_page()
    {
        var notification = await RenderAsync(new Digest(), hasPreferences: false);

        Assert.DoesNotContain("references", notification.Html, StringComparison.Ordinal);
        Assert.DoesNotContain("references", notification.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_mail_written_in_html_in_code_keeps_its_own_content()
    {
        var mail = await RenderAsync(new CodeMail());

        Assert.Equal("<p>Own html</p>", mail.Html);
        Assert.Equal("Own text", mail.Text);
    }

    [Fact]
    public void An_html_mail_without_a_plain_text_version_fails()
    {
        Assert.Throws<ArgumentException>(() => new MailContent("Subject", " ", "<p>Only html</p>"));
    }

    [Fact]
    public void Each_mail_type_declares_its_model_contract()
    {
        var catalog = Provider().GetRequiredService<MailTemplateCatalog>();

        var welcome = Assert.Single(catalog.All(), m => m.Name == "app.welcome");
        Assert.Equal("Sent to a new user.", welcome.Description);
        Assert.Equal(MailKind.Transactional, welcome.Kind);
        Assert.Equal(["name", "link"], welcome.Fields.Select(f => f.Name));
        Assert.Contains(MailTemplateCatalog.ContextVariables, v => v.Name == "recipient");
        Assert.Contains(catalog.All(), m => m is { Name: "app.digest", Kind: MailKind.Notification });
    }

    private static ServiceProvider Provider(Action<IServiceCollection>? extra = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddModeratoMail(configure: o =>
        {
            o.AppName = "Test App";
            o.AppUrl = new Uri("https://app.test");
            o.System = new SenderProfile("noreply@app.test");
        });
        services.AddMailTemplate<Welcome>();
        services.AddMailTemplate<Raw>();
        services.AddMailTemplate<Evil>();
        services.AddMailTemplate<Digest>();
        services.AddMailTemplate<CodeMail>();
        services.AddMailTemplate<Typed>();
        extra?.Invoke(services);
        services.AddModeratoMailTemplates();
        return services.BuildServiceProvider();
    }

    private static async Task<MailContent> RenderAsync(IMailTemplate mail,
        MailTenant? tenant = null,
        Action<IServiceCollection>? extra = null,
        bool hasPreferences = true)
    {
        using var provider = Provider(extra);
        var context = new MailContext(
            new MailApp("Test App", new Uri("https://app.test")),
            tenant,
            new MailRecipientContext("Tim", "en", "UTC"),
            new MailLinks(
                new Uri("https://app.test/"),
                new Uri("https://app.test/sign-in"),
                new Uri("https://app.test/account"),
                hasPreferences ? new Uri("https://app.test/account/notifications") : null),
            Now,
            new MailSenderContext("system", null, "noreply@app.test"))
        {
            Kind = mail is Digest ? MailKind.Notification : MailKind.Transactional,
        };
        return await provider.GetRequiredService<IMailRenderer>()
            .RenderAsync(mail, context, TestContext.Current.CancellationToken);
    }

    private sealed record Welcome(string Name, string Link) : IMailTemplate<Welcome>, IMarkdownMail
    {
        public static string Description => "Sent to a new user.";

        MarkdownMailText IMarkdownMail.Text(string language) => new(
            "Welcome {{ name }} to {{ app.name }}",
            "Hello **{{ name }}**\n\n[Start]({{ link }})");

        static string IMailTemplate<Welcome>.Name => "app.welcome";
    }

    private sealed record Raw(string Body, string Link = "https://app.test") : IMailTemplate<Raw>, IMarkdownMail
    {
        public static string Description => "Test.";

        MarkdownMailText IMarkdownMail.Text(string language) => new("Raw", Body);

        static string IMailTemplate<Raw>.Name => "app.raw";
    }

    private sealed record Evil(string Body) : IMailTemplate<Evil>, IMarkdownMail
    {
        private const string Link = "[x](https://evil.test)";

        public string V { get; } = Link;

        public string[] List { get; } = [Link];

        public object[] Objects { get; } = [Link];

        public string[][] Nested { get; } = [[Link]];

        public IReadOnlyList<Code> Codes { get; } = [new(Link)];

        public string[] Letters { get; } = ["a", "b", "c"];

        public static string Description => "Test.";

        MarkdownMailText IMarkdownMail.Text(string language) => new("Evil", Body);

        static string IMailTemplate<Evil>.Name => "app.evil";
    }

    private sealed record Digest : IMailTemplate<Digest>, IMarkdownMail
    {
        public static string Description => "A digest.";

        public static MailKind Kind => MailKind.Notification;

        MarkdownMailText IMarkdownMail.Text(string language) => new("Digest", "Things happened.");

        static string IMailTemplate<Digest>.Name => "app.digest";
    }

    private readonly record struct Code(string Value)
    {
        public override string ToString() => Value;
    }

    private sealed record Typed(string Status, Code Code, Uri Link) : IMailTemplate<Typed>, IMarkdownMail
    {
        public static string Description => "Typed values.";

        MarkdownMailText IMarkdownMail.Text(string language) => new(
            "Typed",
            "{{ code }} {{ link }}\n\n{% if status == \"in-progress\" %}RUNNING{% else %}OTHER{% endif %}");

        static string IMailTemplate<Typed>.Name => "app.typed";
    }

    private sealed class OwnLayout : IMailLayout
    {
        public string Html(string bodyHtml, MailContext context, MailStyle style) => bodyHtml;

        public string Text(string bodyText, MailContext context) => bodyText;
    }

    private sealed record CodeMail : IMailTemplate<CodeMail>
    {
        public static string Description => "Own html.";

        public MailContent Render(MailContext context) => new("Own", "Own text", "<p>Own html</p>");

        static string IMailTemplate<CodeMail>.Name => "app.code";
    }
}
