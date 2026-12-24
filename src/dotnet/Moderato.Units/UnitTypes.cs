using Moderato.Units.Primitives;

namespace Moderato.Units;

/// <summary>The levels the app declared with <see cref="Unit"/> and <see cref="Unit{TParent}"/>.</summary>
public static class UnitTypes
{
    /// <summary>The unit type one level higher; <see langword="null"/> for a unit type on the highest level.</summary>
    /// <param name="unitType">A type that inherits <see cref="Unit"/>.</param>
    public static Type? ParentOf(Type unitType)
    {
        ArgumentNullException.ThrowIfNull(unitType);
        if (!unitType.IsSubclassOf(typeof(Unit)))
            throw new ArgumentException($"{unitType.Name} is not a unit type: inherit Unit.", nameof(unitType));

        for (var type = unitType; type is not null; type = type.BaseType)
        {
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Unit<>))
                return type.GetGenericArguments()[0];
        }

        return null;
    }

    /// <summary>The unit types above this one, nearest first.</summary>
    /// <param name="unitType">A type that inherits <see cref="Unit"/>.</param>
    /// <exception cref="InvalidOperationException">The unit types are below each other in a circle.</exception>
    public static IReadOnlyList<Type> Above(Type unitType)
    {
        var above = new List<Type>();
        for (var parent = ParentOf(unitType); parent is not null; parent = ParentOf(parent))
        {
            if (parent == unitType || above.Contains(parent))
            {
                throw new InvalidOperationException(
                    $"{unitType.Name} is below itself: unit types start at a highest level.");
            }

            above.Add(parent);
        }

        return above;
    }
}
