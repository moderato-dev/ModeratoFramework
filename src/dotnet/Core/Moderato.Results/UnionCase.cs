using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Moderato.Results;

// Makes a TError of any error it lists. A generic type cannot name the cases of its union, so the constructor is
// looked up once per error type. The analyzer (MOD0109) reports an error that is not in the union.
internal static class UnionCase<TError>
    where TError : notnull
{
    private static readonly ConcurrentDictionary<Type, Func<object, object>?> Conversions = new();

    public static TError From(DomainError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        if (error is TError same)
            return same;

        var convert = Conversions.GetOrAdd(error.GetType(), static type => UnionCase.Find(typeof(TError), type))
            ?? throw new ArgumentException(
                $"{error.GetType().Name} is not an error of {typeof(TError).Name}. Add it to the union, or return "
                    + "another error.",
                nameof(error));
        return (TError)convert(error);
    }
}

internal static class UnionCase
{
    // The case that is nearest to the error wins, as in C#; a union in the union comes last.
    public static Func<object, object>? Find(Type union, Type error)
    {
        if (!typeof(IUnion).IsAssignableFrom(union))
            return null;

        var cases = union.GetConstructors()
            .Where(constructor => constructor.GetParameters().Length == 1)
            .ToDictionary(constructor => constructor.GetParameters()[0].ParameterType);
        for (var type = error; type is not null; type = type.BaseType)
        {
            if (cases.TryGetValue(type, out var constructor))
                return ConstructorInvoker.Create(constructor).Invoke;
        }

        foreach (var (type, constructor) in cases)
        {
            if (Find(type, error) is not { } inner)
                continue;

            var outer = ConstructorInvoker.Create(constructor);
            return value => outer.Invoke(inner(value));
        }

        return null;
    }
}
