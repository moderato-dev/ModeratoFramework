using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Moderato.Notifications.Abstractions;

namespace Moderato.Notifications;

/// <summary>A text that wins over the text in code, such as one an admin wrote: Markdown with <c>{{ field }}</c>
/// placeholders, no HTML.</summary>
/// <param name="Title">The title, one line.</param>
/// <param name="Body">The body.</param>
public sealed record NotificationTextOverride(string Title, string Body);

/// <summary>Texts that win over the text in code (<c>Moderato.Modules.NotificationTemplates</c>). Asked for every
/// notification at the moment it is dispatched.</summary>
public interface INotificationTextSource
{
    /// <summary>Finds the text of a type in a channel and language; no tenant is the host scope.</summary>
    /// <param name="typeKey">The key of the notification type.</param>
    /// <param name="channel">The channel key.</param>
    /// <param name="language">The language.</param>
    /// <param name="tenantId">The tenant of the notification.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The text, or <see langword="null"/> to use the one in code.</returns>
    Task<NotificationTextOverride?> FindAsync(
        string typeKey,
        string channel,
        string language,
        Guid? tenantId,
        CancellationToken cancellationToken);
}

/// <summary>One placeholder a notification text can use.</summary>
/// <param name="Name">The name between the braces.</param>
/// <param name="Type">The type, readable (<c>string</c>, <c>number</c>).</param>
public sealed record NotificationTextField(string Name, string Type);

/// <summary>What is wrong with a changed text.</summary>
/// <param name="Code">The kind: <c>html</c>, <c>unknown-field</c>, <c>syntax</c>, <c>empty</c> or <c>multiline</c>.
/// </param>
/// <param name="Message">What is wrong, in English.</param>
/// <param name="IsInTitle">In the title; else in the body.</param>
/// <param name="Field">The unknown field, if any.</param>
public sealed record NotificationTextProblem(
    string Code,
    string Message,
    bool IsInTitle,
    string? Field = null
);

/// <summary>The rules of changed notification texts (NO-17): Markdown with placeholders, no HTML. The same rules as
/// those of mail texts.</summary>
public static partial class NotificationTextRules
{
    /// <summary>The placeholders of a type: its plain values (text, numbers, dates, yes/no).</summary>
    /// <param name="type">The notification type.</param>
    /// <returns>The fields.</returns>
    public static IReadOnlyList<NotificationTextField> FieldsOf(NotificationTypeDefinition type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return [.. ValueProperties(type.Type).Select(p => new NotificationTextField(
            CamelCase(p.Name), Describe(p.PropertyType)))];
    }

    /// <summary>Checks a changed text: one line title, no HTML, only known fields, closed braces.</summary>
    /// <param name="text">The title or body.</param>
    /// <param name="isTitle">The text is the title.</param>
    /// <param name="fields">The fields that may be used.</param>
    /// <returns>The problems; none when the text can be used.</returns>
    public static IReadOnlyList<NotificationTextProblem> Check(
        string text, bool isTitle, IReadOnlyList<NotificationTextField> fields)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(fields);
        var problems = new List<NotificationTextProblem>();
        if (string.IsNullOrWhiteSpace(text))
            problems.Add(new("empty", "The text is empty.", isTitle));
        if (isTitle && text.Contains('\n', StringComparison.Ordinal))
            problems.Add(new("multiline", "The title is one line.", isTitle));
        if (HtmlTag().IsMatch(text))
            problems.Add(new("html", "HTML is not allowed: use Markdown.", isTitle));
        var withoutFields = Placeholder().Replace(text, string.Empty);
        if (withoutFields.Contains("{{", StringComparison.Ordinal)
            || withoutFields.Contains("}}", StringComparison.Ordinal))
            problems.Add(new("syntax", "A placeholder is not closed: use {{ name }}.", isTitle));
        foreach (Match match in Placeholder().Matches(text))
        {
            var name = match.Groups["name"].Value;
            if (!fields.Any(f => f.Name == name))
                problems.Add(new("unknown-field", $"Unknown field '{name}'.", isTitle, name));
        }

        return problems;
    }

    /// <summary>Fills the placeholders.</summary>
    /// <param name="text">The text.</param>
    /// <param name="values">The value per field name.</param>
    /// <returns>The text; <see langword="null"/> when it uses a field the values do not have.</returns>
    public static string? Render(string text, IReadOnlyDictionary<string, string> values)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(values);
        var missing = false;
        var result = Placeholder().Replace(text, match =>
        {
            if (values.TryGetValue(match.Groups["name"].Value, out var value))
                return value;

            missing = true;
            return string.Empty;
        });
        return missing ? null : result;
    }

    /// <summary>The values of a notification by field name.</summary>
    /// <param name="model">The notification.</param>
    /// <param name="language">The language of the text, for the format of dates and numbers.</param>
    /// <returns>The values, as text of the culture of the language.</returns>
    public static IReadOnlyDictionary<string, string> ValuesOf(INotificationType model, string language)
    {
        ArgumentNullException.ThrowIfNull(model);
        var culture = CultureOf(language);
        return ValueProperties(model.GetType()).ToDictionary(
            p => CamelCase(p.Name),
            p => Convert.ToString(p.GetValue(model), culture) ?? string.Empty,
            StringComparer.Ordinal);
    }

    /// <summary>A notification of the type with sample values (<c>[name]</c> for text), to show the text before it is
    /// sent; without sending anything.</summary>
    /// <param name="type">The notification type.</param>
    /// <returns>The sample.</returns>
    /// <exception cref="InvalidOperationException">No sample can be made, such as for a type with values that are not
    /// plain.</exception>
    public static INotificationType Sample(NotificationTypeDefinition type)
    {
        ArgumentNullException.ThrowIfNull(type);
        var json = new Dictionary<string, object?>();
        foreach (var p in type.Type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.CanWrite))
            json[p.Name] = SampleValue(p);

        return (INotificationType?)JsonSerializer.Deserialize(JsonSerializer.Serialize(json), type.Type)
            ?? throw new InvalidOperationException($"No sample of notification type '{type.Key}' can be made.");
    }

    private static CultureInfo CultureOf(string? language)
    {
        try
        {
            return string.IsNullOrEmpty(language) ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo(language);
        }
        catch (CultureNotFoundException)
        {
            return CultureInfo.InvariantCulture;
        }
    }

    private static object? SampleValue(PropertyInfo property)
    {
        var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
        if (type == typeof(string))
            return $"[{CamelCase(property.Name)}]";

        if (type == typeof(bool))
            return true;

        if (type == typeof(Guid))
            return Guid.Empty;

        if (type == typeof(DateTimeOffset) || type == typeof(DateTime))
            return new DateTimeOffset(2026, 1, 15, 9, 0, 0, TimeSpan.Zero);

        if (type == typeof(DateOnly))
            return "2026-01-15";

        if (type.IsEnum)
            return Convert.ChangeType(
                Enum.GetValues(type).Cast<object>().FirstOrDefault() ?? 0, Enum.GetUnderlyingType(type),
                CultureInfo.InvariantCulture);

        if (type == typeof(char))
            return "a";

        if (type.IsPrimitive || type == typeof(decimal))
            return 1;

        return null;
    }

    private static IEnumerable<PropertyInfo> ValueProperties(Type type) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanWrite && p.CanRead && IsPlain(p.PropertyType))
            .OrderBy(p => p.Name, StringComparer.Ordinal);

    private static bool IsPlain(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        return type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(decimal)
            || type == typeof(Guid) || type == typeof(DateTimeOffset) || type == typeof(DateTime)
            || type == typeof(DateOnly);
    }

    private static string Describe(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type == typeof(string))
            return "text";

        if (type == typeof(bool))
            return "yes/no";

        if (type == typeof(DateTimeOffset) || type == typeof(DateTime) || type == typeof(DateOnly))
            return "date";

        return type.IsPrimitive || type == typeof(decimal) ? "number" : "text";
    }

    private static string CamelCase(string name) => char.ToLowerInvariant(name[0]) + name[1..];

    [GeneratedRegex(@"\{\{\s*(?<name>[A-Za-z][A-Za-z0-9]*)\s*\}\}")]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"</?[A-Za-z!][^>]*>")]
    private static partial Regex HtmlTag();
}
