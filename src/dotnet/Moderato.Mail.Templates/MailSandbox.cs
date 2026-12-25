using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text.Encodings.Web;
using Fluid;
using Fluid.Values;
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

        // raw, escape and escape_once mark a value as already safe: it would skip the encoder (ML-23).
        foreach (var name in new[] { "raw", "escape", "escape_once" })
            options.Filters.AddFilter(name, static (input, _, _) => new StringValue(input.ToStringValue()));

        // A list writes each item through the encoder.
        options.ValueConverters.Add(static value =>
            value is not string && value is IEnumerable<string> items
                ? new EncodedArrayValue(items.Select(static i => new StringValue(i)).ToArray())
                : null);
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

// A list written out as {{ list }} puts each item through the encoder (ML-23); everything else is the ArrayValue.
internal sealed class EncodedArrayValue(
    FluidValue[] items
) : FluidValue
{
    private readonly ArrayValue _inner = new(items);
    private readonly FluidValue[] _items = items;

    public override FluidValues Type => _inner.Type;

    public override bool Equals(FluidValue other) => _inner.Equals(other);

    public override bool ToBooleanValue() => _inner.ToBooleanValue();

    public override decimal ToNumberValue() => _inner.ToNumberValue();

    public override object ToObjectValue() => _inner.ToObjectValue();

    public override string ToStringValue() => _inner.ToStringValue();

    public override ValueTask<FluidValue> GetValueAsync(string name, TemplateContext context) =>
        _inner.GetValueAsync(name, context);

    public override ValueTask<FluidValue> GetIndexAsync(FluidValue index, TemplateContext context) =>
        _inner.GetIndexAsync(index, context);

    public override bool Equals(object? obj) => _inner.Equals(obj);

    public override int GetHashCode() => _inner.GetHashCode();

    public override IEnumerable<FluidValue> Enumerate(TemplateContext context) => _inner.Enumerate(context);

    public override async ValueTask WriteToAsync(TextWriter writer, TextEncoder encoder, CultureInfo cultureInfo)
    {
        foreach (var item in _items)
            await writer.WriteAsync(encoder.Encode(item.ToStringValue())).ConfigureAwait(false);
    }
}
