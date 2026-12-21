using System.Globalization;
using System.Text;

namespace Moderato.Localization.MessageFormat;

/// <summary>
/// Formats a parsed <see cref="IcuMessage"/> for a culture. Never throws on data: a missing argument is shown as its
/// placeholder (<c>{name}</c>) and picks <c>other</c>; <see langword="null"/> is empty text.
/// </summary>
internal static class IcuFormatter
{
    private const string NumberFormat = "#,##0.###";
    private const string IntegerFormat = "#,##0";
    private const string PercentFormat = "P0";
    private const int MaxCachedCapacity = 4096;

    [ThreadStatic]
    private static StringBuilder? t_cachedBuilder;

    public static string Format(IcuMessage message, IReadOnlyDictionary<string, object?> arguments, CultureInfo culture)
    {
        var builder = t_cachedBuilder ?? new StringBuilder(128);
        t_cachedBuilder = null;
        try
        {
            Append(builder, message, new Context(arguments, culture), pound: default);
            return builder.ToString();
        }
        finally
        {
            if (builder.Capacity <= MaxCachedCapacity)
            {
                _ = builder.Clear();
                t_cachedBuilder = builder;
            }
        }
    }

    private static void Append(StringBuilder builder, IcuMessage message, Context context, Pound pound)
    {
        foreach (var node in message.Nodes)
        {
            switch (node)
            {
                case IcuText text:
                    _ = builder.Append(text.Text);
                    break;
                case IcuArgument argument:
                    AppendArgument(builder, argument, context);
                    break;
                case IcuPound:
                    AppendPound(builder, pound, context.Culture);
                    break;
                case IcuPlural plural:
                    AppendPlural(builder, plural, context);
                    break;
                case IcuSelect select:
                    Append(builder, Choose(select, context), context, pound);
                    break;
                default:
                    throw new InvalidOperationException($"Unknown ICU node {node.GetType().Name}.");
            }
        }
    }

    private static void AppendArgument(StringBuilder builder, IcuArgument argument, Context context)
    {
        if (!context.Arguments.TryGetValue(argument.Name, out var value))
        {
            _ = builder.Append('{').Append(argument.Name).Append('}');
            return;
        }

        var culture = context.Culture;
        _ = (argument.Type, value) switch
        {
            (_, null) => builder,
            (IcuArgumentType.Simple, DateTime date) => builder.Append(date.ToString("g", culture)),
            (IcuArgumentType.Simple, DateTimeOffset date) => builder.Append(date.ToString("g", culture)),
            (IcuArgumentType.Simple or IcuArgumentType.Number, _) when IsNumber(value) => AppendNumber(
                builder,
                value,
                argument.Style,
                culture),
            (IcuArgumentType.Date or IcuArgumentType.Time, _) when CanFormat(argument.Type, value) =>
                builder.Append(((IFormattable)value).ToString(DateFormat(argument), culture)),
            (_, string text) => builder.Append(text),
            (_, bool flag) => builder.Append(flag ? "true" : "false"),
            (_, IFormattable formattable) => builder.Append(formattable.ToString(null, culture)),
            _ => builder.Append(value),
        };
    }

    private static StringBuilder AppendNumber(StringBuilder builder, object value, IcuStyle style, CultureInfo culture)
    {
        var format = style switch
        {
            IcuStyle.Integer => IntegerFormat,
            IcuStyle.Percent => PercentFormat,
            _ => NumberFormat,
        };
        return builder.Append(((IFormattable)value).ToString(format, culture));
    }

    private static string DateFormat(IcuArgument argument) => (argument.Type, argument.Style) switch
    {
        (IcuArgumentType.Date, IcuStyle.Long or IcuStyle.Full) => "D",
        (IcuArgumentType.Date, _) => "d",
        (_, IcuStyle.Short) => "t",
        _ => "T",
    };

    private static void AppendPound(StringBuilder builder, Pound pound, CultureInfo culture)
    {
        if (pound.Number is { } number)
        {
            _ = builder.Append(number.ToString(NumberFormat, culture));
        }
        else if (pound.Name is not null)
        {
            _ = builder.Append('{').Append(pound.Name).Append('}');
        }
        else
        {
            _ = builder.Append('#');
        }
    }

    private static void AppendPlural(StringBuilder builder, IcuPlural plural, Context context)
    {
        if (!context.Arguments.TryGetValue(plural.Name, out var value) || !TryGetDecimal(value, out var number))
        {
            Append(builder, plural.Other, context, new Pound(null, plural.Name));
            return;
        }

        foreach (var @case in plural.Cases)
        {
            if (@case.Exact == number)
            {
                Append(builder, @case.Message, context, new Pound(number - plural.Offset, null));
                return;
            }
        }

        var shown = number - plural.Offset;
        var displayed = Normalize(Math.Round(Math.Abs(shown), 3, MidpointRounding.AwayFromZero));
        var category = PluralRules.Select(
            context.Culture.TwoLetterISOLanguageName,
            displayed,
            displayed.Scale,
            plural.IsOrdinal);
        var message = plural.Other;
        foreach (var @case in plural.Cases)
        {
            if (@case.Exact is null && @case.Category == category)
            {
                message = @case.Message;
                break;
            }
        }

        Append(builder, message, context, new Pound(shown, null));
    }

    private static IcuMessage Choose(IcuSelect select, Context context)
    {
        if (!context.Arguments.TryGetValue(select.Name, out var value) || value is null)
        {
            return select.Other;
        }

        var key = value switch
        {
            string text => text,
            bool flag => flag ? "true" : "false",
            Enum member => IcuNames.SelectKey(member.ToString()),
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString(),
        };
        foreach (var @case in select.Cases)
        {
            if (string.Equals(@case.Key, key, StringComparison.Ordinal))
            {
                return @case.Message;
            }
        }

        return select.Other;
    }

    /// <summary>Removes trailing zeros, so <see cref="decimal.Scale"/> is the number of visible decimals.</summary>
    private static decimal Normalize(decimal value) => value / 1.000000000000000000000000000000000m;

    private static bool IsNumber(object value) =>
        value is byte or sbyte or short or ushort or int or uint or long or ulong
        or float or double or decimal or Int128 or UInt128 or Half;

    private static bool CanFormat(IcuArgumentType type, object value) =>
        value is DateTime or DateTimeOffset || (type == IcuArgumentType.Date ? value is DateOnly : value is TimeOnly);

    private static bool TryGetDecimal(object? value, out decimal number)
    {
        try
        {
            switch (value)
            {
                case double d when double.IsFinite(d):
                    number = (decimal)d;
                    return true;
                case float f when float.IsFinite(f):
                    number = (decimal)f;
                    return true;
                case byte or sbyte or short or ushort or int or uint or long or ulong or decimal:
                    number = Convert.ToDecimal(value, CultureInfo.InvariantCulture);
                    return true;
                default:
                    number = 0;
                    return false;
            }
        }
        catch (OverflowException)
        {
            number = 0;
            return false;
        }
    }

    private readonly record struct Context(IReadOnlyDictionary<string, object?> Arguments, CultureInfo Culture);

    /// <summary>What <c>#</c> shows: the plural number, or the placeholder when the argument is missing.</summary>
    private readonly record struct Pound(decimal? Number, string? Name);
}
