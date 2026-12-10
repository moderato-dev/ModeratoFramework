namespace Moderato.Testing.Integration.Tests;

public sealed class GeneratingTestData
{
    private sealed record Customer(string Name, string Email);

    [Fact]
    public void Every_run_generates_the_same_data() =>
        Assert.Equal(TestData.CreateFaker().Name.FullName(), TestData.CreateFaker().Name.FullName());

    [Fact]
    public void The_same_scope_always_generates_the_same_data() =>
        Assert.Equal(
            TestData.CreateFaker(nameof(The_same_scope_always_generates_the_same_data)).Internet.Email(),
            TestData.CreateFaker(nameof(The_same_scope_always_generates_the_same_data)).Internet.Email());

    [Fact]
    public void Tests_sharing_a_database_use_their_own_scope_so_unique_values_do_not_collide() =>
        Assert.NotEqual(
            TestData.CreateFaker("Opening_an_account").Internet.Email(),
            TestData.CreateFaker("Closing_an_account").Internet.Email());

    [Fact]
    public void A_typed_faker_is_seeded_too()
    {
        Customer Generate() => TestData.CreateFaker<Customer>("customers")
            .CustomInstantiator(f => new Customer(f.Name.FullName(), f.Internet.Email()))
            .Generate();

        Assert.Equal(Generate(), Generate());
    }

    [Fact]
    public void The_seed_is_a_published_constant() => Assert.Equal(20261210, TestData.Seed);
}
