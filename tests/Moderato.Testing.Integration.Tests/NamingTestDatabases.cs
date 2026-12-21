namespace Moderato.Testing.Integration.Tests;

public sealed class NamingTestDatabases
{
    [Fact]
    public void The_name_is_the_prefix_the_test_class_name_and_a_random_suffix()
    {
        var name = TestDatabase.CreateName("Banking.IntegrationTests.OpeningAnAccount");

        Assert.Matches("^moderato_test_OpeningAnAccount_[0-9a-f]{12}$", name);
    }

    [Fact]
    public void Two_databases_for_the_same_class_get_different_names() =>
        Assert.NotEqual(TestDatabase.CreateName("OpeningAnAccount"), TestDatabase.CreateName("OpeningAnAccount"));

    [Theory]
    [InlineData("Banking.Tests.Outer+Nested", "Outer_Nested")]
    [InlineData("Generic`1", "Generic_1")]
    [InlineData("Ünïcode Class", "_n_code_Class")]
    public void Characters_outside_letters_digits_and_underscores_become_underscores(
        string testClass,
        string expected) =>
        Assert.StartsWith(
            $"{TestDatabase.NamePrefix}{expected}_",
            TestDatabase.CreateName(testClass),
            StringComparison.Ordinal);

    [Fact]
    public void A_very_long_class_name_is_cut_to_stay_within_the_SQL_Server_limit_of_128_characters()
    {
        var name = TestDatabase.CreateName(new string('A', 300));

        Assert.Equal(128, name.Length);
        Assert.Matches("_[0-9a-f]{12}$", name);
    }
}
