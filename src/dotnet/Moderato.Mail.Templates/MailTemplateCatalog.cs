using System.Collections;
using System.Reflection;
using Moderato.Mail.Abstractions;

namespace Moderato.Mail.Templates;

/// <summary>One placeholder a mail can use.</summary>
/// <param name="Name">The name in the template (<c>{{ name }}</c>).</param>
/// <param name="Type">The type, readable (<c>string</c>, <c>list of OrderLine</c>).</param>
public sealed record MailModelField(string Name, string Type);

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
);

/// <summary>The registered mail types with their model contracts, plus the variables every mail has.</summary>
public sealed class MailTemplateCatalog
{
    /// <summary>The variables every mail can use, filled in when it is sent.</summary>
    public static IReadOnlyList<MailModelField> ContextVariables { get; } =
    [
        new("app", "app (name, url)"),
        new("tenant", "tenant (id, name, slug, branding)"),
        new("recipient", "recipient (displayName, language, timeZone)"),
        new("links", "links (signIn, account, notificationPreferences)"),
        new("sender", "sender (profile, displayName, address)"),
        new("date", "date and time of sending"),
        new("branding", "tenant branding values (logo, color)"),
    ];

    private readonly MailTemplates _templates;

    internal MailTemplateCatalog(MailTemplates templates) => _templates = templates;

    /// <summary>The mail types.</summary>
    /// <returns>Name, description, kind and fields of each.</returns>
    public IReadOnlyList<MailTemplateInfo> All() =>
    [
        .. _templates.Registrations.Select(r => new MailTemplateInfo(r.Name, r.Description, r.Kind, FieldsOf(r.Type))),
    ];

    internal static IReadOnlyList<MailModelField> FieldsOf(Type model) =>
    [
        .. model.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.GetIndexParameters().Length == 0 && p.GetMethod?.IsPublic == true)
            .Where(p => p.Name != nameof(IMailTemplate.Language))
            .Select(p => new MailModelField(MailSandbox.CamelCase(p.Name), Readable(p.PropertyType))),
    ];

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
