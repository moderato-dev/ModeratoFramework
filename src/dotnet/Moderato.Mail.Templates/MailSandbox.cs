using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text;
using Fluid;
using Fluid.Values;
using Moderato.Mail.Abstractions;

namespace Moderato.Mail.Templates;

// Fluid, sandboxed (ML-13): only public properties of the model graph and context records, no includes or code.
// Strings are escaped as they enter the template (ML-23): a value is never Markdown or HTML.
internal sealed class MailSandbox
{
    private static readonly FluidParser Parser = new();
    private readonly TemplateOptions _markdown = Options(isEscaping: true);
    private readonly TemplateOptions _plain = Options(isEscaping: false);

    public MailSandbox(IEnumerable<Type> modelTypes)
    {
        Type[] contextTypes =
        [
            typeof(MailApp), typeof(MailTenant), typeof(MailRecipientContext), typeof(MailLinks),
            typeof(MailSenderContext),
        ];
        var types = contextTypes.Concat(modelTypes).ToList();
        foreach (var options in new[] { _markdown, _plain })
        {
            var allowed = new HashSet<Type>();
            foreach (var type in types)
                Allow(options, allowed, type);
        }
    }

    public async Task<string> RenderMarkdownAsync(string source, MailContext context, IMailTemplate model) =>
        await RenderAsync(_markdown, source, context, model).ConfigureAwait(false);

    // The subject: plain text, one line.
    public async Task<string> RenderSubjectAsync(string source, MailContext context, IMailTemplate model)
    {
        var subject = await RenderAsync(_plain, source, context, model).ConfigureAwait(false);
        return string.Join(' ', subject.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)).Trim();
    }

    private static async Task<string> RenderAsync(
        TemplateOptions options,
        string source,
        MailContext context,
        IMailTemplate model)
    {
        if (!Parser.TryParse(source, out var template, out var error))
            throw new InvalidOperationException($"A mail text does not parse: {error}");

        var fluid = new TemplateContext(options);
        foreach (var property in model.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.GetIndexParameters().Length == 0 && property.GetMethod?.IsPublic == true)
                fluid.SetValue(CamelCase(property.Name), property.GetValue(model)!);
        }

        fluid.SetValue("app", context.App);
        fluid.SetValue("tenant", context.Tenant!);
        fluid.SetValue("recipient", context.Recipient);
        fluid.SetValue("links", context.Links);
        fluid.SetValue("sender", context.Sender);
        fluid.SetValue("date", context.SendDate);
        fluid.SetValue("branding", context.Tenant?.Branding ?? new Dictionary<string, string>());
        return await template.RenderAsync(fluid, NullEncoder.Default).ConfigureAwait(false);
    }

    private static TemplateOptions Options(bool isEscaping)
    {
        var options = new TemplateOptions { MemberAccessStrategy = new DefaultMemberAccessStrategy() };
        options.MemberAccessStrategy.MemberNameStrategy = MemberNameStrategies.CamelCase;
        options.FileProvider = null;
        if (isEscaping)
            options.ValueConverters.Add(Escaped);

        return options;
    }

    private static object? Escaped(object value) =>
        value is string text ? new StringValue(MailEscaping.Escape(text)) : null;

    // The type and, recursively, the types of its properties (lists and nullables unwrapped).
    private static void Allow(TemplateOptions options, HashSet<Type> allowed, Type type)
    {
        type = Unwrap(type);
        if (IsScalar(type) || !allowed.Add(type))
            return;

        options.MemberAccessStrategy.Register(type);
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            Allow(options, allowed, property.PropertyType);
    }

    private static Type Unwrap(Type type)
    {
        if (Nullable.GetUnderlyingType(type) is { } inner)
            return Unwrap(inner);

        if (type.IsArray)
            return Unwrap(type.GetElementType()!);

        if (type != typeof(string) && type.IsGenericType && typeof(IEnumerable).IsAssignableFrom(type))
            return Unwrap(type.GetGenericArguments()[^1]);

        return type;
    }

    private static bool IsScalar(Type type) =>
        type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(decimal) || type == typeof(Guid)
        || type == typeof(DateTime) || type == typeof(DateTimeOffset) || type == typeof(TimeSpan) || type == typeof(Uri)
        || type == typeof(object) || type.Namespace?.StartsWith("System", StringComparison.Ordinal) == true;

    internal static string CamelCase(string name) =>
        string.Create(CultureInfo.InvariantCulture, $"{char.ToLowerInvariant(name[0])}{name[1..]}");
}

internal static class MailEscaping
{
    // Every ASCII punctuation character is backslash-escaped: valid Markdown for all of them, and the plain text
    // version unescapes them again.
    public static string Escape(string text)
    {
        var escaped = new StringBuilder(text.Length + 8);
        foreach (var character in text)
        {
            if (char.IsAsciiLetterOrDigit(character) || !char.IsAscii(character) || char.IsWhiteSpace(character)
                || char.IsControl(character))
            {
                escaped.Append(character);
            }
            else
            {
                escaped.Append('\\').Append(character);
            }
        }

        return escaped.ToString();
    }
}
