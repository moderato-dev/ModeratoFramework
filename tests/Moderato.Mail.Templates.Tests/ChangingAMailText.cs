using Microsoft.Extensions.DependencyInjection;
using Moderato.Mail.Abstractions;

namespace Moderato.Mail.Templates.Tests;

public sealed class ChangingAMailText
{
    private const string Order = "sales.order-placed";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public void The_original_text_is_the_one_in_code_in_the_asked_language()
    {
        using var provider = Provider();
        using var scope = provider.CreateScope();
        var editing = scope.ServiceProvider.GetRequiredService<MailTextEditing>();

        Assert.Equal("Bestelling {{ number }}", editing.Original(Order, "nl").Subject);
        Assert.Equal("Order {{ number }}", editing.Original(Order, "en").Subject);
    }

    [Fact]
    public async Task The_preview_is_the_mail_with_sample_data()
    {
        using var provider = Provider();
        using var scope = provider.CreateScope();
        var editing = scope.ServiceProvider.GetRequiredService<MailTextEditing>();

        var mail = await editing.PreviewAsync(
            Order,
            new("Order {{ number }} at {{ app.name }}", """
                Hello {{ recipient.displayName }}, {{ total }} on {{ placedAt | date: "%Y" }}

                {% for line in lines %}- {{ line.name }}
                {% endfor %}

                ::: button
                [Open]({{ orderLink }})
                :::
                """),
            "en",
            MailRecipient.User("1", "ada@app.test", "Ada"),
            tenantId: null,
            Token);

        Assert.Equal("Order Number at Test App", mail.Subject);
        Assert.Contains("Hello Ada, 3 on 2026", mail.Text, StringComparison.Ordinal);
        Assert.Contains("- Name\n- Name", mail.Text, StringComparison.Ordinal);
        Assert.Contains("href=\"https://example.com/\"", mail.Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_mail_type_can_give_its_own_sample()
    {
        using var provider = Provider();
        using var scope = provider.CreateScope();
        var editing = scope.ServiceProvider.GetRequiredService<MailTextEditing>();

        var mail = await editing.PreviewAsync(
            "sales.strict", editing.Original("sales.strict", "en"), "en", new("user", "1", "a@app.test"), null, Token);

        Assert.Equal("Code AB-12", mail.Subject);
    }

    [Theory]
    [InlineData("{{ number }} {{ tenant.name }} {{ branding.anything }} {{ recipient.language }}")]
    [InlineData("{% for line in lines %}{{ forloop.index }} {{ line.name | upcase }}{% endfor %}")]
    [InlineData("{% if lines.size > 1 %}{{ lines.first.name }}{% else %}{{ lines[0].name }}{% endif %}")]
    [InlineData("See <https://example.com> and 1 < 2")]
    public void A_text_with_the_fields_of_the_mail_has_no_problems(string body) => Assert.Empty(Check(body));

    [Theory]
    [InlineData("{{ nummer }}", MailTextProblemKind.UnknownField, "nummer")]
    [InlineData("{{ app.nam }}", MailTextProblemKind.UnknownField, "app.nam")]
    [InlineData("{% if nummer %}x{% endif %}", MailTextProblemKind.UnknownField, "nummer")]
    [InlineData("{% for line in lines %}{{ line.nam }}{% endfor %}", MailTextProblemKind.UnknownField, "line.nam")]
    [InlineData("{% for line in lines %}{% endfor %}{{ line.name }}", MailTextProblemKind.UnknownField, "line")]
    [InlineData("{% for i in (1..900000000) %}x{% endfor %}", MailTextProblemKind.NotAllowed, "..")]
    [InlineData("{{ number | replace: 'a', 'aaaaaaaa' }}", MailTextProblemKind.NotAllowed, "replace")]
    [InlineData("Hello <b>you</b>", MailTextProblemKind.Html, "<b>")]
    [InlineData("<div>\nHello\n</div>", MailTextProblemKind.Html, "<div>")]
    [InlineData(" ", MailTextProblemKind.Empty, "")]
    public void A_text_that_cannot_be_used_says_why(string body, MailTextProblemKind kind, string name) =>
        Assert.Equal([new MailTextProblem(kind, IsInSubject: false, name)], Check(body));

    [Theory]
    [InlineData("{{ number")]
    [InlineData("{% if number %}x")]
    [InlineData("{% assign a = number %}{{ a }}")]
    [InlineData("{% capture a %}x{% endcapture %}")]
    [InlineData("{% include 'x' %}")]
    public void A_text_with_a_wrong_or_forbidden_tag_does_not_parse(string body) =>
        Assert.Equal(MailTextProblemKind.Syntax, Assert.Single(Check(body)).Kind);

    [Fact]
    public async Task A_changed_text_is_sent_in_place_of_the_original_of_its_tenant_and_language()
    {
        var tenant = Guid.NewGuid();
        var texts = new Texts(new("Changed {{ number }}", "Body"));

        var changed = await SendAsync(texts, tenant);

        Assert.Equal("Changed 42", changed.Subject);
        Assert.Equal((Order, "nl", tenant), texts.Asked);
    }

    [Fact]
    public async Task A_changed_text_that_no_longer_fits_the_mail_gives_way_to_the_original()
    {
        var mail = await SendAsync(new Texts(new("Changed", "{{ removedField }}")), Guid.NewGuid());

        Assert.Equal("Bestelling 42", mail.Subject);
    }

    [Fact]
    public void The_contract_tells_the_fields_of_a_field_and_which_mails_have_a_text()
    {
        using var provider = Provider();
        var all = provider.GetRequiredService<MailTemplateCatalog>().All();

        var order = all.Single(mail => mail.Name == Order);
        Assert.True(order.IsMarkdown);
        Assert.Equal(["name"], order.Fields.Single(field => field.Name == "lines").Fields.Select(f => f.Name));
        Assert.False(all.Single(mail => mail.Name == "sales.code").IsMarkdown);
        Assert.Contains(
            MailTemplateCatalog.ContextVariables.Single(variable => variable.Name == "recipient").Fields,
            field => field.Name == "language");
    }

    private static IReadOnlyList<MailTextProblem> Check(string body)
    {
        using var provider = Provider();
        using var scope = provider.CreateScope();
        return scope.ServiceProvider.GetRequiredService<MailTextEditing>().Check(Order, new("Subject", body));
    }

    private static async Task<MailContent> SendAsync(IMailTextSource texts, Guid tenantId)
    {
        using var provider = Provider(services => services.AddSingleton(texts));
        using var scope = provider.CreateScope();
        var context = new MailContext(
            new MailApp("Test App", new Uri("https://app.test")),
            Tenant: null,
            new MailRecipientContext("Tim", "nl", "UTC"),
            new MailLinks(new("https://app.test/a"), new("https://app.test/b"), new("https://app.test/c")),
            DateTimeOffset.UnixEpoch,
            new MailSenderContext("system", null, "noreply@app.test"))
        {
            TenantId = tenantId,
        };
        return await scope.ServiceProvider.GetRequiredService<IMailRenderer>().RenderAsync(
            new OrderPlaced("42", 10, DateTimeOffset.UnixEpoch, [], "https://app.test"), context, Token);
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
        services.AddMailTemplate<OrderPlaced>();
        services.AddMailTemplate<Strict>();
        services.AddMailTemplate<InCode>();
        services.AddModeratoMailTemplates();
        extra?.Invoke(services);
        return services.BuildServiceProvider(validateScopes: true);
    }

    private sealed class Texts(
        MarkdownMailText text
    ) : IMailTextSource
    {
        public (string, string, Guid?) Asked { get; private set; }

        public Task<MarkdownMailText?> FindAsync(
            string mailType,
            string language,
            Guid? tenantId,
            CancellationToken cancellationToken)
        {
            Asked = (mailType, language, tenantId);
            return Task.FromResult<MarkdownMailText?>(text);
        }
    }

    private sealed record OrderLine(string Name);

    private sealed record OrderPlaced(
        string Number,
        decimal Total,
        DateTimeOffset PlacedAt,
        IReadOnlyList<OrderLine> Lines,
        string OrderLink
    ) : IMailTemplate<OrderPlaced>, IMarkdownMail
    {
        static string IMailTemplate<OrderPlaced>.Name => Order;

        public static string Description => "Test.";

        public MarkdownMailText Text(string language) =>
            new(language == "nl" ? "Bestelling {{ number }}" : "Order {{ number }}", "Hello");
    }

    private sealed record Strict : IMailTemplate<Strict>, IMarkdownMail
    {
        public Strict(string code) =>
            Code = code.Contains('-', StringComparison.Ordinal) ? code : throw new ArgumentException("No code.");

        public string Code { get; }

        public static Strict? Sample => new("AB-12");

        static string IMailTemplate<Strict>.Name => "sales.strict";

        public static string Description => "Test.";

        public MarkdownMailText Text(string language) => new("Code {{ code }}", "Hello");
    }

    private sealed record InCode : IMailTemplate<InCode>
    {
        static string IMailTemplate<InCode>.Name => "sales.code";

        public static string Description => "Test.";

        public MailContent Render(MailContext context) => new("Code", "Text");
    }
}
