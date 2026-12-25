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

        var escaped = new EscapeEveryOutput().VisitTemplate(template);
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
        return await escaped.RenderAsync(fluid, encoder).ConfigureAwait(false);
    }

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

        options.Captured = static (_, value, _) =>
            ValueTask.FromResult(EscapeEveryOutput.MarkCaptured(value));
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
