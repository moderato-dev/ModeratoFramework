using System.Collections;
using System.Reflection;
using Moderato.Mail.Abstractions;

namespace Moderato.Mail.Templates;

/// <summary>One placeholder a mail can use.</summary>
/// <param name="Name">The name in the template (<c>{{ name }}</c>).</param>
/// <param name="Type">The type, readable (<c>string</c>, <c>list of OrderLine</c>).</param>
public sealed record MailModelField(string Name, string Type)
{
    /// <summary>The fields of this field, or of one item when it is a list; empty for a plain value.</summary>
    public IReadOnlyList<MailModelField> Fields { get; init; } = [];
}

/// <summary>The contract of a mail type (ML-14): what an editor may offer, check and preview.</summary>
/// <param name="Name">The name of the mail type.</param>
/// <param name="Description">When it is sent, or its goal.</param>
/// <param name="Kind">Transactional or notification.</param>
/// <param name="Fields">The fields of the model of this mail.</param>
public sealed record MailTemplateInfo(
    string Name,
    string Description,
    MailKind Kind,
    IReadOnlyList<MailModelField> Fields
)
{
    /// <summary>The text is Markdown, so an admin can change it; else the whole mail is written in code.</summary>
    public bool IsMarkdown { get; init; }
}

/// <summary>The registered mail types with their model contracts, plus the variables every mail has.</summary>
public sealed class MailTemplateCatalog
{
    /// <summary>The variables every mail can use, filled in when it is sent.</summary>
    public static IReadOnlyList<MailModelField> ContextVariables { get; } =
    [
        new("app", "app (name, url)")
        {
            Fields = MembersOf(typeof(MailApp), 0),
        },
        new("tenant", "tenant (id, name, slug, branding)")
        {
            Fields = MembersOf(typeof(MailTenant), 0),
        },
        new("recipient", "recipient (displayName, language, timeZone)")
        {
            Fields = MembersOf(typeof(MailRecipientContext), 0),
        },
        new("links", "links (home, signIn, account, notificationPreferences)")
        {
            Fields = MembersOf(typeof(MailLinks), 0),
        },
        new("sender", "sender (profile, displayName, address)")
        {
            Fields = MembersOf(typeof(MailSenderContext), 0),
        },
        new("date", "date and time of sending"),
        new("branding", "tenant branding values (logo, color)"),
    ];

    // A model that contains itself ends here.
    private const int MaxDepth = 4;

    private readonly MailTemplates _templates;

    internal MailTemplateCatalog(MailTemplates templates) => _templates = templates;

    /// <summary>The mail types.</summary>
    /// <returns>Name, description, kind and fields of each.</returns>
    public IReadOnlyList<MailTemplateInfo> All() =>
    [
        .. _templates.Registrations.Select(r => new MailTemplateInfo(r.Name, r.Description, r.Kind, FieldsOf(r.Type))
        {
            IsMarkdown = typeof(IMarkdownMail).IsAssignableFrom(r.Type),
        }),
    ];

    /// <summary>The text of a Markdown mail as the app wrote it.</summary>
    /// <param name="mailType">The name of the mail type.</param>
    /// <param name="language">The language.</param>
    /// <exception cref="InvalidOperationException">Not a registered Markdown mail, or it needs a
    /// <see cref="IMailTemplate{TSelf}.Sample"/>.</exception>
    public MarkdownMailText Original(string mailType, string language) =>
        ((IMarkdownMail)MailSamples.Of(_templates.Markdown(mailType))).Text(language);

    internal static IReadOnlyList<MailModelField> FieldsOf(Type model) =>
        [.. MembersOf(model, 0).Where(field => field.Name != MailSandbox.CamelCase(nameof(IMailTemplate.Language)))];

    private static IReadOnlyList<MailModelField> MembersOf(Type type, int depth)
    {
        var inner = MailSandbox.Unwrap(type);
        if (depth > MaxDepth || MailSandbox.IsScalar(inner))
            return [];

        return
        [
            .. inner.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.GetIndexParameters().Length == 0 && p.GetMethod?.IsPublic == true)
                .Select(p => new MailModelField(MailSandbox.CamelCase(p.Name), Readable(p.PropertyType))
                {
                    Fields = MembersOf(p.PropertyType, depth + 1),
                }),
        ];
    }

    private static string Readable(Type type)
    {
        if (Nullable.GetUnderlyingType(type) is { } inner)
            return Readable(inner);

        if (type != typeof(string) && type.IsGenericType && typeof(IEnumerable).IsAssignableFrom(type))
            return $"list of {Readable(type.GetGenericArguments()[^1])}";

        return type.Name switch
        {
            "String" => "string",
            "Int32" or "Int64" => "number",
            "Decimal" or "Double" => "decimal",
            "Boolean" => "yes/no",
            "DateTimeOffset" or "DateTime" => "date and time",
            _ => type.Name,
        };
    }
}

internal static class MarkdownMails
{
    public static MailTemplateRegistration Markdown(this MailTemplates templates, string mailType) =>
        templates.Find(mailType) is { } registration && typeof(IMarkdownMail).IsAssignableFrom(registration.Type)
            ? registration
            : throw new InvalidOperationException($"'{mailType}' is not a registered Markdown mail.");
}
