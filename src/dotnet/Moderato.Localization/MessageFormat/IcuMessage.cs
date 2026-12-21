// Shared source: compiled into Moderato.Localization (net11) and linked into Moderato.Localization.Generators
// (netstandard2.0), so the runtime and the build-time checks parse identically. Keep it netstandard2.0-compatible.
namespace Moderato.Localization.MessageFormat;

/// <summary>A parsed ICU message: a sequence of nodes. Immutable; parse once, format many times.</summary>
internal sealed class IcuMessage
{
    private string[]? _argumentNames;

    public IcuMessage(IcuNode[] nodes, IcuArgumentReference[] arguments)
    {
        Nodes = nodes;
        Arguments = arguments;
    }

    /// <summary>Gets the nodes in order.</summary>
    public IcuNode[] Nodes { get; }

    /// <summary>
    /// Gets each distinct placeholder (also nested ones) with the position of its first use, in order of appearance.
    /// </summary>
    public IReadOnlyList<IcuArgumentReference> Arguments { get; }

    /// <summary>Gets the distinct placeholder names in order of appearance.</summary>
    public IReadOnlyList<string> ArgumentNames =>
        _argumentNames ??= Arguments.Select(argument => argument.Name).ToArray();
}

/// <summary>A placeholder name and the position (character offset in the pattern) of its first use.</summary>
internal sealed class IcuArgumentReference(
    string name,
    int position
)
{
    public string Name { get; } = name;

    public int Position { get; } = position;
}

/// <summary>A part of a message.</summary>
internal abstract class IcuNode;

/// <summary>Literal text, with apostrophe escapes already resolved.</summary>
internal sealed class IcuText(
    string text
) : IcuNode
{
    public string Text { get; } = text;
}

/// <summary>
/// <c>{name}</c>, <c>{name, number[, style]}</c>, <c>{name, date[, style]}</c> or <c>{name, time[, style]}</c>.
/// </summary>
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

/// <summary><c>#</c> inside a plural: the plural number minus the offset.</summary>
internal sealed class IcuPound : IcuNode
{
    public static readonly IcuPound Instance = new();

    private IcuPound()
    {
    }
}

/// <summary><c>{name, plural, ...}</c> or <c>{name, selectordinal, ...}</c>.</summary>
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

    /// <summary>Gets the cases other than <c>other</c>, in source order.</summary>
    public IcuPluralCase[] Cases { get; } = cases;

    public IcuMessage Other { get; } = other;
}

/// <summary>A plural case: an exact value (<c>=N</c>) or a CLDR category.</summary>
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

/// <summary><c>{name, select, key {...} other {...}}</c>.</summary>
internal sealed class IcuSelect(
    string name,
    IcuSelectCase[] cases,
    IcuMessage other
) : IcuNode
{
    public string Name { get; } = name;

    /// <summary>Gets the cases other than <c>other</c>, in source order.</summary>
    public IcuSelectCase[] Cases { get; } = cases;

    public IcuMessage Other { get; } = other;
}

/// <summary>A select case.</summary>
internal sealed class IcuSelectCase(
    string key,
    IcuMessage message
)
{
    public string Key { get; } = key;

    public IcuMessage Message { get; } = message;
}

/// <summary>The argument types of the supported subset.</summary>
internal enum IcuArgumentType
{
    Simple,
    Number,
    Date,
    Time,
}

/// <summary>
/// The styles of the supported subset (<c>number</c>: integer, percent; <c>date</c>/<c>time</c>: short … full).
/// </summary>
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

/// <summary>CLDR plural categories.</summary>
internal enum PluralCategory
{
    Zero,
    One,
    Two,
    Few,
    Many,
    Other,
}

/// <summary>Why a pattern is not valid ICU, and where (character offset in the pattern).</summary>
internal sealed class IcuParseError(
    int position,
    string reason
)
{
    public int Position { get; } = position;

    public string Reason { get; } = reason;
}

/// <summary>Outcome of <see cref="IcuParser.Parse"/>: the message, or the error.</summary>
internal sealed class IcuParseResult(
    IcuMessage? message,
    IcuParseError? error
)
{
    public IcuMessage? Message { get; } = message;

    public IcuParseError? Error { get; } = error;
}
