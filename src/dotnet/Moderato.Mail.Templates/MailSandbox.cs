using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Encodings.Web;
using Fluid;
using Fluid.Ast;
using Fluid.Values;
using Moderato.Mail.Abstractions;

namespace Moderato.Mail.Templates;

// Fluid, sandboxed (ML-13): only public properties of the model graph and context records, no includes or code.
// Values are escaped on the way out (ML-23), not in: comparisons in the template see the real value.
internal sealed class MailSandbox
{
    // Far more than a mail needs; stops a text whose loops do not end in time.
    private const int MaxSteps = 50_000;

    // Steps do not limit the length: 50,000 long steps are gigabytes.
    private const int MaxLength = 500_000;

    private static readonly FluidParser Parser = CreateParser();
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
        await RenderAsync(isSubject: false, source, context, model).ConfigureAwait(false);

    // The subject: plain text, one line.
    public async Task<string> RenderSubjectAsync(string source, MailContext context, IMailTemplate model)
    {
        var subject = await RenderAsync(isSubject: true, source, context, model).ConfigureAwait(false);
        return string.Join(' ', subject.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)).Trim();
    }

    private async Task<string> RenderAsync(
        bool isSubject,
        string source,
        MailContext context,
        IMailTemplate model)
    {
        if (!Parser.TryParse(source, out var template, out var error))
            throw new InvalidOperationException($"A mail text does not parse: {error}");

        var escaped = new EscapeEveryOutput().VisitTemplate(template);
        var fluid = new TemplateContext(isSubject ? _plain : _markdown);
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
        return await WriteAsync(escaped, fluid, isSubject).ConfigureAwait(false);
    }

    private static async Task<string> WriteAsync(IFluidTemplate template, TemplateContext fluid, bool isSubject)
    {
        TextEncoder encoder = isSubject ? NullEncoder.Default : MarkdownEncoder.Instance;
        using var writer = new CappedWriter(MaxLength);
        try
        {
            await template.RenderAsync(writer, fluid, encoder).ConfigureAwait(false);
            return writer.ToString();
        }
        catch (Exception exception) when (IsLimit(exception))
        {
            throw new MailTextException(new(MailTextProblemKind.TooLong, isSubject, ""), exception);
        }
        // A filter with a format or number it cannot use.
        catch (Exception exception) when (exception is FormatException or ArithmeticException or ArgumentException)
        {
            throw new MailTextException(
                new(MailTextProblemKind.Syntax, isSubject, exception.Message), exception);
        }
    }

    // Of Fluid (statements, levels; it has no type of its own for them) or the length.
    private static bool IsLimit(Exception exception) =>
        exception is InvalidOperationException
        && exception.Message.StartsWith("The maximum ", StringComparison.Ordinal);

    // include and render read other templates; cycle writes values outside an output, so it would skip the escaping;
    // Fluid renders nothing for liquid.
    private static FluidParser CreateParser()
    {
        var parser = new FluidParser();
        foreach (var tag in new[] { "include", "render", "cycle", "liquid" })
            parser.RegisteredTags.Remove(tag);

        return parser;
    }

    private static TemplateOptions Options()
    {
        var options = new TemplateOptions { MemberAccessStrategy = new DefaultMemberAccessStrategy() };
        options.MemberAccessStrategy.MemberNameStrategy = MemberNameStrategies.CamelCase;
        options.FileProvider = null;
        options.MaxSteps = MaxSteps;

        // One value can be gigabytes: a width is refused before the filter makes the text.
        RefuseWide(options, "format_number", IsWideNumberFormat);
        RefuseWide(options, "date", IsWideDateFormat);

        options.Captured = static (_, value, _) =>
            ValueTask.FromResult(EscapeEveryOutput.MarkCaptured(value));
        return options;
    }

    private static void RefuseWide(TemplateOptions options, string name, Func<string, bool> isWide)
    {
        if (!options.Filters.TryGetValue(name, out var filter))
            throw new InvalidOperationException($"Fluid has no filter '{name}'.");

        options.Filters.AddFilter(name, (input, arguments, context) =>
            isWide(arguments.At(0).ToStringValue())
                ? throw CappedWriter.TooLong()
                : filter(input, arguments, context));
    }

    // "D900000000": a letter and its number of digits.
    private static bool IsWideNumberFormat(string format) =>
        format.Length > 3 && char.IsAsciiLetter(format[0]) && !format.AsSpan(1).ContainsAnyExceptInRange('0', '9');

    // "%900000000Y": a width between the percent sign and its letter.
    private static bool IsWideDateFormat(string format)
    {
        var digits = 0;
        var isDirective = false;
        foreach (var character in format)
        {
            if (character == '%' || char.IsAsciiLetter(character))
                (isDirective, digits) = (character == '%', 0);
            else if (isDirective && char.IsAsciiDigit(character) && ++digits > 3)
                return true;
        }

        return false;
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

    internal static Type Unwrap(Type type)
    {
        if (Nullable.GetUnderlyingType(type) is { } inner)
            return Unwrap(inner);

        if (type.IsArray)
            return Unwrap(type.GetElementType()!);

        if (type != typeof(string) && type.IsGenericType && typeof(IEnumerable).IsAssignableFrom(type))
            return Unwrap(type.GetGenericArguments()[^1]);

        return type;
    }

    internal static bool IsScalar(Type type) =>
        type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(decimal) || type == typeof(Guid)
        || type == typeof(DateTime) || type == typeof(DateTimeOffset) || type == typeof(TimeSpan) || type == typeof(Uri)
        || type == typeof(object) || type.Namespace?.StartsWith("System", StringComparison.Ordinal) == true;

    internal static string CamelCase(string name) =>
        string.Create(CultureInfo.InvariantCulture, $"{char.ToLowerInvariant(name[0])}{name[1..]}");
}

// Stops while the text is written: afterwards the memory is already used.
internal sealed class CappedWriter(
    int maxLength
) : StringWriter(CultureInfo.InvariantCulture)
{
    public override void Write(char value)
    {
        Reserve(1);
        base.Write(value);
    }

    public override void Write(char[] buffer, int index, int count)
    {
        Reserve(count);
        base.Write(buffer, index, count);
    }

    public override void Write(ReadOnlySpan<char> buffer)
    {
        Reserve(buffer.Length);
        GetStringBuilder().Append(buffer);
    }

    public override void Write(string? value)
    {
        Reserve(value?.Length ?? 0);
        base.Write(value);
    }

    public static InvalidOperationException TooLong() => new("The maximum length of a mail text has been reached.");

    private void Reserve(int count)
    {
        if (count > maxLength - GetStringBuilder().Length)
            throw TooLong();
    }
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

// Turns the result of every output into plain text first, whatever its type or filters; Fluid then sends that text
// through the encoder. Fluid itself writes lists and the results of raw and escape without it.
internal sealed class EscapeEveryOutput : AstRewriter
{
    // The values of capture blocks, by reference: the values inside were escaped when the block was written.
    private static readonly ConditionalWeakTable<FluidValue, object> Captured = [];

    public static FluidValue MarkCaptured(FluidValue block)
    {
        var text = new StringValue(block.ToStringValue(), encode: false);
        Captured.Add(text, true);
        return text;
    }

    protected override Statement VisitOutputStatement(OutputStatement outputStatement) =>
        new OutputStatement(new PlainText(outputStatement.Expression));

    private sealed class PlainText(
        Expression inner
    ) : Expression
    {
        public override async ValueTask<FluidValue> EvaluateAsync(TemplateContext context)
        {
            var value = await inner.EvaluateAsync(context).ConfigureAwait(false);
            if (Captured.TryGetValue(value, out _))
                return value;

            using var text = new StringWriter(context.CultureInfo);
            await value.WriteToAsync(text, NullEncoder.Default, context.CultureInfo).ConfigureAwait(false);
            return new StringValue(text.ToString());
        }
    }
}
