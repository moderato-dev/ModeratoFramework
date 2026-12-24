namespace Moderato.Units;

/// <summary>The settable <see cref="IUnitContext"/> of a DI scope (scoped); unset = in no unit.</summary>
public sealed class UnitContextAccessor : IUnitContext
{
    /// <inheritdoc/>
    public UnitPath? Path { get; private set; }

    /// <summary>Puts this scope in a unit. Setting the same path again is allowed; another one is an error.</summary>
    /// <param name="path">The unit with every unit above it.</param>
    /// <exception cref="InvalidOperationException">The scope already belongs to another unit.</exception>
    public void Set(UnitPath path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (Path is { } current && !current.Units.SequenceEqual(path.Units))
        {
            throw new InvalidOperationException(
                $"This scope already belongs to unit '{current}'; a scope belongs to one unit. Create a scope per "
                + "unit.");
        }

        Path = path;
    }
}
