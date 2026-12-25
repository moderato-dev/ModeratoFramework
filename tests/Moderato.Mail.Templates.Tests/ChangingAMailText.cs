using Microsoft.Extensions.DependencyInjection;
using Moderato.Mail.Abstractions;

namespace Moderato.Mail.Templates.Tests;

public sealed class ChangingAMailText
{
    private const string Order = "sales.order-placed";

    private const string FourLoops =
        "{% for a in lines %}{% for b in lines %}{% for c in lines %}{% for d in lines %}x"
        + "{% endfor %}{% endfor %}{% endfor %}{% endfor %}";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public void The_original_text_is_the_one_in_code_in_the_asked_language()
    {
        using var provider = Provider();
        var catalog = provider.GetRequiredService<MailTemplateCatalog>();

        Assert.Equal("Bestelling {{ number }}", catalog.Original(Order, "nl").Subject);
        Assert.Equal("Order {{ number }}", catalog.Original(Order, "en").Subject);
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

        var original = provider.GetRequiredService<MailTemplateCatalog>().Original("sales.strict", "en");

        var mail = await editing.PreviewAsync(
            "sales.strict", original, "en", new("user", "1", "a@app.test"), null, Token);

        Assert.Equal("Code AB-12", mail.Subject);
    }

    [Theory]
    [InlineData("{{ number }} {{ tenant.name }} {{ branding.anything }} {{ recipient.language }}")]
    [InlineData("{% for line in lines %}{{ forloop.index }} {{ line.name | upcase }}{% endfor %}")]
    [InlineData("{% if lines.size > 1 %}{{ lines.first.name }}{% else %}{{ lines[0].name }}{% endif %}")]
    [InlineData("See <https://example.com> and 1 < 2")]
    [InlineData("[a]({{ links.account }}) [b]({{links.account}}) [c]({{ app.url }}/orders)")]
    [InlineData("[d](https://a.test/{{number}}?x=1) [e](/account)")]
    [InlineData("[a](mailto:{{number}}@a.test) [b](tel:+3212345678)")]
    [InlineData("[a]({% if number %}https://a.test{% endif %})")]
    public void A_text_with_the_fields_of_the_mail_has_no_problems(string body) => Assert.Empty(Check(body));

    [Theory]
    [InlineData("{{ nummer }}", MailTextProblemKind.UnknownField, "nummer")]
    [InlineData("{{ app.nam }}", MailTextProblemKind.UnknownField, "app.nam")]
    [InlineData("{% if nummer %}x{% endif %}", MailTextProblemKind.UnknownField, "nummer")]
    [InlineData("{% for line in lines %}{{ line.nam }}{% endfor %}", MailTextProblemKind.UnknownField, "line.nam")]
    [InlineData("{% for line in lines %}{% endfor %}{{ line.name }}", MailTextProblemKind.UnknownField, "line")]
    [InlineData("{% for i in (1..900000000) %}x{% endfor %}", MailTextProblemKind.NotAllowed, "..")]
    [InlineData("{{ number | replace: 'a', 'aaaaaaaa' }}", MailTextProblemKind.NotAllowed, "replace")]
    [InlineData(FourLoops, MailTextProblemKind.NotAllowed, "for (4x)")]
    [InlineData("Hello <b>you</b>", MailTextProblemKind.Html, "<b>")]
    [InlineData("<div>\nHello\n</div>", MailTextProblemKind.Html, "<div>")]
    [InlineData("[x](javascript:alert(1))", MailTextProblemKind.Link, "javascript:alert(1)")]
    [InlineData("[x](javascript:{{ number }})", MailTextProblemKind.Link, "javascript:{{ }}")]
    [InlineData("[x][1]\n\n[1]: data:text/html,hi", MailTextProblemKind.Link, "data:text/html,hi")]
    [InlineData("<file:///etc/hosts>", MailTextProblemKind.Link, "file:///etc/hosts")]
    [InlineData("::: button\n[x](shop.test/orders)\n:::", MailTextProblemKind.Link, "shop.test/orders")]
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

    [Theory]
    [InlineData(">")]
    [InlineData("[a\n")]
    public void A_text_that_nests_too_deep_is_a_problem_of_the_body(string part)
    {
        var problem = Assert.Single(Check(string.Concat(Enumerable.Repeat(part, 1_000))));

        Assert.Equal((MailTextProblemKind.Syntax, false), (problem.Kind, problem.IsInSubject));
    }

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
    public async Task A_changed_text_that_becomes_too_long_with_the_real_data_gives_way_to_the_original()
    {
        var text = new MarkdownMailText("Changed", $"{{% for line in lines %}}{new string('x', 19_000)}{{% endfor %}}");

        Assert.Equal("Changed", (await SendAsync(new Texts(text), Guid.NewGuid(), lines: 2)).Subject);
        Assert.Equal("Bestelling 42", (await SendAsync(new Texts(text), Guid.NewGuid(), lines: 100)).Subject);
    }

    [Fact]
    public async Task A_changed_text_that_nests_too_deep_with_the_real_data_gives_way_to_the_original()
    {
        var text = new MarkdownMailText("Changed", "{% for line in lines %}[{{ line.name }}\n{% endfor %}");

        Assert.Equal("Changed", (await SendAsync(new Texts(text), Guid.NewGuid(), lines: 2)).Subject);
        Assert.Equal("Bestelling 42", (await SendAsync(new Texts(text), Guid.NewGuid(), lines: 200)).Subject);
    }

    [Theory]
    [InlineData("{{ total | format_number: 'D900000000' }}", MailTextProblemKind.TooLong)]
    [InlineData("{{ total | format_number: 'F900000000' }}", MailTextProblemKind.TooLong)]
    [InlineData("{{ placedAt | date: '%900000000Y' }}", MailTextProblemKind.TooLong)]
    [InlineData("{{ total | round: 99 }}", MailTextProblemKind.Syntax)]
    [InlineData("{{ total | format_number: 'Q' }}", MailTextProblemKind.Syntax)]
    [InlineData("{{ total | times: 79228162514264337593543950335 }}", MailTextProblemKind.Syntax)]
    public async Task A_text_that_cannot_be_written_with_the_sample_says_why(string body, MailTextProblemKind kind)
    {
        var exception = await Assert.ThrowsAsync<MailTextException>(() => PreviewAsync(body));

        Assert.Equal((kind, false), (exception.Problem.Kind, exception.Problem.IsInSubject));
    }

    // By length, by steps and by levels.
    [Theory]
    [InlineData(11, 18_000)]
    [InlineData(16, 0)]
    [InlineData(22, 0)]
    public async Task Loops_in_loops_stop_at_the_limits_of_a_mail(int depth, int length)
    {
        var loops = string.Concat(Enumerable.Repeat("{% for a in lines %}", depth));
        var ends = string.Concat(Enumerable.Repeat("{% endfor %}", depth));

        var exception = await Assert.ThrowsAsync<MailTextException>(
            () => PreviewAsync($"{loops}{new string('x', length)}{ends}"));

        Assert.Equal(MailTextProblemKind.TooLong, exception.Problem.Kind);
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

    private static async Task<MailContent> PreviewAsync(string body)
    {
        using var provider = Provider();
        using var scope = provider.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<MailTextEditing>().PreviewAsync(
            Order, new("Subject", body), "en", MailRecipient.User("1", "ada@app.test", "Ada"), tenantId: null, Token);
    }

    private static async Task<MailContent> SendAsync(IMailTextSource texts, Guid tenantId, int lines = 0)
    {
        using var provider = Provider(services => services.AddSingleton(texts));
        using var scope = provider.CreateScope();
        var context = new MailContext(
            new MailApp("Test App", new Uri("https://app.test")),
            Tenant: null,
            new MailRecipientContext("Tim", "nl", "UTC"),
            new MailLinks(
                new("https://app.test/"),
                new("https://app.test/a"), new("https://app.test/b"), new("https://app.test/c")),
            DateTimeOffset.UnixEpoch,
            new MailSenderContext("system", null, "noreply@app.test"))
        {
            TenantId = tenantId,
        };
        var orderLines = Enumerable.Repeat(new OrderLine("A"), lines).ToList();
        var order = new OrderPlaced("42", 10, DateTimeOffset.UnixEpoch, orderLines, "https://app.test");
        return await scope.ServiceProvider.GetRequiredService<IMailRenderer>().RenderAsync(
            order, context, Token);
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
    ) : IMailTemplate<OrderPlaced>,
        IMarkdownMail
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
