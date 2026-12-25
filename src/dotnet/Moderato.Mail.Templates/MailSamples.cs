using System.Collections;
using System.Reflection;
using Moderato.Mail.Abstractions;

namespace Moderato.Mail.Templates;

// The model of a preview: the sample of the mail type, else values made from the constructor of the record.
internal static class MailSamples
{
    private const int MaxDepth = 5;
    private const int ListLength = 2;
    private static readonly DateTimeOffset Date = new(2026, 1, 15, 9, 30, 0, TimeSpan.Zero);

    public static IMailTemplate Of(MailTemplateRegistration registration)
    {
        if (registration.Sample is { } sample)
            return sample;

        try
        {
            return (IMailTemplate)Create(registration.Type, 0)!;
        }
        catch (Exception exception) when (exception is TargetInvocationException or MissingMethodException
            or ArgumentException or InvalidOperationException)
        {
            throw new InvalidOperationException(
                $"Mail type '{registration.Name}' has no sample and none can be made ({exception.GetType().Name}): "
                + $"declare one on {registration.Type.Name} (static {registration.Type.Name}? Sample).",
                exception);
        }
    }

    private static object? Value(Type type, string name, int depth)
    {
        if (Nullable.GetUnderlyingType(type) is { } inner)
            return Value(inner, name, depth);

        if (type == typeof(string))
            return Text(name);

        if (type == typeof(Uri))
            return new Uri("https://example.com/");

        if (type == typeof(DateTimeOffset))
            return Date;

        if (type == typeof(DateTime))
            return Date.UtcDateTime;

        if (type == typeof(DateOnly))
            return DateOnly.FromDateTime(Date.UtcDateTime);

        if (type == typeof(TimeSpan))
            return TimeSpan.FromHours(1);

        if (type == typeof(Guid))
            return Guid.Empty;

        if (type == typeof(bool))
            return true;

        if (type.IsEnum)
            return Enum.GetValues(type).GetValue(0);

        if (type.IsPrimitive || type == typeof(decimal))
            return Convert.ChangeType(3, type, System.Globalization.CultureInfo.InvariantCulture);

        if (type.IsGenericType && type.Name.Contains("Dictionary", StringComparison.Ordinal))
            return Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(type.GetGenericArguments()));

        if (ItemOf(type) is { } item)
            return List(item, name, depth);

        return depth >= MaxDepth ? null : Create(type, depth + 1);
    }

    private static object? Create(Type type, int depth)
    {
        // A record also has a copy constructor: it takes the record itself.
        var constructor = type.GetConstructors()
            .Where(c => c.GetParameters() is not [{ } only] || only.ParameterType != type)
            .MaxBy(c => c.GetParameters().Length);
        return constructor is null
            ? Activator.CreateInstance(type)
            : constructor.Invoke([.. constructor.GetParameters().Select(p => Value(p.ParameterType, p.Name!, depth))]);
    }

    private static Array List(Type item, string name, int depth)
    {
        var list = Array.CreateInstance(item, depth >= MaxDepth ? 0 : ListLength);
        for (var i = 0; i < list.Length; i++)
            list.SetValue(Value(item, name, depth + 1), i);

        return list;
    }

    private static Type? ItemOf(Type type) =>
        type.IsArray ? type.GetElementType()
        : type.IsGenericType && typeof(IEnumerable).IsAssignableFrom(type) ? type.GetGenericArguments()[0]
        : null;

    // `orderNumber` reads as "Order number"; a link has to be one, or the button of the mail does not work.
    private static string Text(string name)
    {
        if (name.EndsWith("link", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith("url", StringComparison.OrdinalIgnoreCase))
            return "https://example.com/";

        var words = string.Concat(name.Select(c => char.IsUpper(c) ? $" {char.ToLowerInvariant(c)}" : $"{c}")).Trim();
        return $"{char.ToUpperInvariant(words[0])}{words[1..]}";
    }
}
