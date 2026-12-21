using Bogus;

namespace Moderato.Testing.Integration;

/// <summary>
/// Deterministic test data: Bogus with a fixed seed, so a failing test fails the same way on every run. Tests that
/// share a database pass their own scope (e.g. the test name), so unique values (e-mail, IBAN) do not collide between
/// tests.
/// </summary>
public static class TestData
{
    /// <summary>The seed of all generated data.</summary>
    public const int Seed = 20261210;

    /// <summary>Creates a seeded <see cref="Faker"/>.</summary>
    /// <param name="scope">Gives this scope its own, still fixed, sequence; <see langword="null"/> = <see cref="Seed"/>
    /// itself.</param>
    /// <returns>A faker that yields the same values on every run.</returns>
    public static Faker CreateFaker(string? scope = null) => new() { Random = new Randomizer(SeedFor(scope)) };

    /// <summary>Creates a seeded <see cref="Faker{T}"/>.</summary>
    /// <typeparam name="T">The type to generate.</typeparam>
    /// <param name="scope">Gives this scope its own, still fixed, sequence; <see langword="null"/> = <see cref="Seed"/>
    /// itself.</param>
    /// <returns>A faker that yields the same values on every run.</returns>
    public static Faker<T> CreateFaker<T>(string? scope = null)
        where T : class => new Faker<T>().UseSeed(SeedFor(scope));

    // FNV-1a: string.GetHashCode differs per process, this does not.
    private static int SeedFor(string? scope)
    {
        if (scope is null)
            return Seed;

        var hash = 2166136261u;
        foreach (var character in scope)
            hash = (hash ^ character) * 16777619u;
        return Seed ^ (int)hash;
    }
}
