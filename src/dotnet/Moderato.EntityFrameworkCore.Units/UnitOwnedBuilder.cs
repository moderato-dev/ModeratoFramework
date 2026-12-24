using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Moderato.Units;
using Moderato.Units.Primitives;

namespace Moderato.EntityFrameworkCore.Units;

/// <summary>What an entity stores next to its own unit.</summary>
public sealed class UnitOwnedBuilder
{
    private readonly EntityTypeBuilder _builder;
    private readonly Type _owner;

    internal UnitOwnedBuilder(EntityTypeBuilder builder, Type owner)
    {
        _builder = builder;
        _owner = owner;
    }

    /// <summary>Also stores the units above, up to and including <typeparamref name="THigher"/>: fast lists over a
    /// higher unit, but moving a unit then changes every row below it (ADR-0065). A foreign key over each unit and its
    /// parent refuses a combination that does not exist; map those unit types with <c>IsUnit()</c>.</summary>
    /// <typeparam name="THigher">A unit type above the owner.</typeparam>
    public UnitOwnedBuilder WithHigherUnitsUpTo<THigher>()
        where THigher : Unit
    {
        if (!UnitTypes.Above(_owner).Contains(typeof(THigher)))
        {
            throw new InvalidOperationException(
                $"{typeof(THigher).Name} is not above {_owner.Name}: {_builder.Metadata.DisplayName()} cannot store it "
                + "as a higher unit.");
        }

        _builder.HasAnnotation(UnitOwnership.HighestStoredAnnotation, typeof(THigher));
        var stored = _builder.Metadata.StoredUnits();
        foreach (var (unit, parent) in stored.Zip(stored.Skip(1)))
        {
            UnitOwnership.AddKey(_builder, parent);
            _builder.HasOne(unit).WithMany()
                .HasForeignKey(UnitOwnership.KeyOf(unit), UnitOwnership.KeyOf(parent))
                .HasPrincipalKey(nameof(Unit.Id), UnitOwnership.ParentIdProperty)
                .OnDelete(DeleteBehavior.Restrict);
        }

        return this;
    }
}
