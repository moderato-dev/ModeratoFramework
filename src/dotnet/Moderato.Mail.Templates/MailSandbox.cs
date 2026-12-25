using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text.Encodings.Web;
using Fluid;
using Moderato.Mail.Abstractions;

namespace Moderato.Mail.Templates;

// Fluid, sandboxed (ML-13): only public properties of the model graph and context records, no includes or code.
// Every value is escaped as it is written out (ML-23): a value is never Markdown or HTML. Not on the way in, so
// comparisons in the template still see the real value.
internal sealed class MailSandbox
{
    private static readonly FluidParser Parser = new();
    private readonly TemplateOptions _markdown = Options();
    private readonly TemplateOptions _plain = Options();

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
        await RenderAsync(_markdown, MarkdownEncoder.Instance, source, context, model).ConfigureAwait(false);

    // The subject: plain text, one line.
    public async Task<string> RenderSubjectAsync(string source, MailContext context, IMailTemplate model)
    {
        var subject = await RenderAsync(_plain, NullEncoder.Default, source, context, model).ConfigureAwait(false);
        return string.Join(' ', subject.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)).Trim();
    }

    private static async Task<string> RenderAsync(
        TemplateOptions options,
        TextEncoder encoder,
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
        return await template.RenderAsync(fluid, encoder).ConfigureAwait(false);
    }

    private static TemplateOptions Options()
    {
        var options = new TemplateOptions { MemberAccessStrategy = new DefaultMemberAccessStrategy() };
        options.MemberAccessStrategy.MemberNameStrategy = MemberNameStrategies.CamelCase;
        options.FileProvider = null;
        return options;
    }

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

// Backslash-escapes every ASCII punctuation character: valid Markdown for all of them, and the plain text version
// unescapes them again.
internal sealed class MarkdownEncoder : TextEncoder
{
    public static MarkdownEncoder Instance { get; } = new();

    public override int MaxOutputCharactersPerInputCharacter => 2;

    public override bool WillEncode(int unicodeScalar) =>
        unicodeScalar is > ' ' and < 0x7F && !char.IsAsciiLetterOrDigit((char)unicodeScalar);

    public override unsafe int FindFirstCharacterToEncode(char* text, int textLength)
    {
        for (var i = 0; i < textLength; i++)
        {
            if (WillEncode(text[i]))
                return i;
        }

        return -1;
    }

    public override unsafe bool TryEncodeUnicodeScalar(
        int unicodeScalar,
        char* buffer,
        int bufferLength,
        out int numberOfCharactersWritten)
    {
        if (bufferLength < 2)
        {
            numberOfCharactersWritten = 0;
            return false;
        }

        buffer[0] = '\\';
        buffer[1] = (char)unicodeScalar;
        numberOfCharactersWritten = 2;
        return true;
    }
}
