// Shared source: compiled into Moderato.Localization (net11) and linked into Moderato.Localization.Generators
// (netstandard2.0), so the runtime and the build-time checks parse identically. Keep it netstandard2.0-compatible.
namespace Moderato.Localization.MessageFormat;

internal sealed class IcuMessage
{
    private string[]? _argumentNames;

    public IcuMessage(IcuNode[] nodes, IcuArgumentReference[] arguments, int[] poundsInSelect)
    {
        Nodes = nodes;
        Arguments = arguments;
        PoundsInSelect = poundsInSelect;
    }

    public IcuNode[] Nodes { get; }

    // Every use, in order; a name can occur more than once.
    public IReadOnlyList<IcuArgumentReference> Arguments { get; }

    // Positions of each '#' directly in a select nested in a plural: FormatJS shows it as text (ADR-0045).
    public IReadOnlyList<int> PoundsInSelect { get; }

    public IReadOnlyList<string> ArgumentNames =>
        _argumentNames ??= Arguments.Select(argument => argument.Name).Distinct(StringComparer.Ordinal).ToArray();
}

internal sealed class IcuArgumentReference(
    string name,
    int position,
    IcuArgumentType? type
)
{
    public string Name { get; } = name;

    public int Position { get; } = position;

    // A plural counts as Number; null for a select.
    public IcuArgumentType? Type { get; } = type;
}

internal abstract class IcuNode;

internal sealed class IcuText(
    string text
) : IcuNode
{
    public string Text { get; } = text;
}

internal sealed class IcuArgument(
    string name,
    IcuArgumentType type,
    IcuStyle style
) : IcuNode
{
    public string Name { get; } = name;

    public IcuArgumentType Type { get; } = type;

    public IcuStyle Style { get; } = style;
}

internal sealed class IcuPound : IcuNode
{
    public static readonly IcuPound Instance = new();

    private IcuPound()
    {
    }
}

internal sealed class IcuPlural(
    string name,
    bool isOrdinal,
    decimal offset,
    IcuPluralCase[] cases,
    IcuMessage other
) : IcuNode
{
    public string Name { get; } = name;

    public bool IsOrdinal { get; } = isOrdinal;

    public decimal Offset { get; } = offset;

    public IcuPluralCase[] Cases { get; } = cases;

    public IcuMessage Other { get; } = other;
}

internal sealed class IcuPluralCase(
    decimal? exact,
    PluralCategory category,
    IcuMessage message
)
{
    public decimal? Exact { get; } = exact;

    public PluralCategory Category { get; } = category;

    public IcuMessage Message { get; } = message;
}

internal sealed class IcuSelect(
    string name,
    IcuSelectCase[] cases,
    IcuMessage other
) : IcuNode
{
    public string Name { get; } = name;

    public IcuSelectCase[] Cases { get; } = cases;

    public IcuMessage Other { get; } = other;
}

internal sealed class IcuSelectCase(
    string key,
    IcuMessage message
)
{
    public string Key { get; } = key;

    public IcuMessage Message { get; } = message;
}

internal enum IcuArgumentType
{
    Simple,
    Number,
    Date,
    Time,
}

internal enum IcuStyle
{
    Default,
    Integer,
    Percent,
    Short,
    Medium,
    Long,
    Full,
}

internal enum PluralCategory
{
    Zero,
    One,
    Two,
    Few,
    Many,
    Other,
}

internal sealed class IcuParseError(
    int position,
    string reason
)
{
    public int Position { get; } = position;

    public string Reason { get; } = reason;
}

internal sealed class IcuParseResult(
    IcuMessage? message,
    IcuParseError? error
)
{
    public IcuMessage? Message { get; } = message;

    public IcuParseError? Error { get; } = error;
}
