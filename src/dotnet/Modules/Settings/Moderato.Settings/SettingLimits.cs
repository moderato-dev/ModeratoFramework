using System.Collections;
using Moderato.Settings.Abstractions;

namespace Moderato.Settings;

internal static class SettingLimits
{
    public static bool Fits(this SettingLimit? limit, object? value)
    {
        if (limit is null)
            return true;

        return value is not null
            && (limit.Minimum is null || Comparer.Default.Compare(value, limit.Minimum) >= 0)
            && (limit.Maximum is null || Comparer.Default.Compare(value, limit.Maximum) <= 0)
            && (limit.Choices is null || ItemsOf(value).All(item => limit.Choices.Contains(item)));
    }

    public static bool IsWithin(this SettingLimit limit, SettingLimit? outer) =>
        (limit.Minimum is null || outer.Fits(limit.Minimum))
        && (limit.Maximum is null || outer.Fits(limit.Maximum))
        && (limit.Choices ?? []).All(choice => outer.Fits(choice));

    // Never empty: an inner limit that shares no value with the outer one, stored before that got tighter, is skipped.
    public static SettingLimit? Narrow(this SettingLimit? outer, SettingLimit? inner)
    {
        if (outer is null || inner is null)
            return outer ?? inner;

        var range = new SettingLimit(
            Highest(outer.Minimum, inner.Minimum),
            Lowest(outer.Maximum, inner.Maximum),
            choices: null);
        var choices = (outer.Choices ?? inner.Choices)?
            .Where(choice => range.Fits(choice) && inner.Fits(choice))
            .ToList();
        var isEmpty = choices is { Count: 0 }
            || (range is { Minimum: { } minimum, Maximum: { } maximum }
                && Comparer.Default.Compare(minimum, maximum) > 0);
        return isEmpty ? outer : new SettingLimit(range.Minimum, range.Maximum, choices);
    }

    // Null: the value has no nearest one. Choices and lists have no order.
    public static object? NearestTo(this SettingLimit limit, object? value)
    {
        if (value is null || limit.Choices is not null)
            return null;

        if (limit.Minimum is not null && Comparer.Default.Compare(value, limit.Minimum) < 0)
            return limit.Minimum;

        return limit.Maximum is not null && Comparer.Default.Compare(value, limit.Maximum) > 0
            ? limit.Maximum
            : value;
    }

    public static IEnumerable<object?> ItemsOf(object value) =>
        value is IEnumerable items and not string ? items.Cast<object?>() : [value];

    private static object? Highest(object? left, object? right)
    {
        if (left is null || right is null)
            return left ?? right;

        return Comparer.Default.Compare(left, right) >= 0 ? left : right;
    }

    private static object? Lowest(object? left, object? right)
    {
        if (left is null || right is null)
            return left ?? right;

        return Comparer.Default.Compare(left, right) <= 0 ? left : right;
    }
}
