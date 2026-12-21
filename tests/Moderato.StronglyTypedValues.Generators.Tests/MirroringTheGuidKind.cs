namespace Moderato.StronglyTypedValues.Generators.Tests;

/// <summary>
/// The generator cannot reference Moderato.StronglyTypedValues, so it keeps its own copy of <see cref="GuidKind"/>
/// (IdGuidKind): same names and values, plus None (0) for IDs that do not wrap a Guid.
/// </summary>
public sealed class MirroringTheGuidKind
{
    [Fact]
    public void The_generator_copy_has_the_same_names_and_values_as_GuidKind()
    {
        var runtime = Enum.GetValues<GuidKind>().Select(kind => (kind.ToString(), (int)kind));
        var generator = Enum.GetValues<IdGuidKind>().Where(kind => kind != IdGuidKind.None).Select(
            kind => (kind.ToString(), (int)kind));

        Assert.Equal(runtime, generator);
    }
}
