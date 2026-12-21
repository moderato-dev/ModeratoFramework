using Xunit;

namespace Moderato.Testing.Architecture.Tests;

public sealed class ContractPropertyExamples
{
    [Fact]
    public void Properties_with_an_example_conform() =>
        ApiConventions.EveryContractPropertyHasAnExample(
            [
                new SchemaProperty("OpenAccountRequest", "name", true),
                new SchemaProperty("OpenAccountResponse", "accountId", true)
            ]);

    [Fact]
    public void Every_property_without_an_example_is_listed_with_its_schema()
    {
        var message = Fixtures.Violations.Of(() => ApiConventions.EveryContractPropertyHasAnExample(
            [
                new SchemaProperty("OpenAccountRequest", "name", false),
                new SchemaProperty("OpenAccountResponse", "accountId", false),
                new SchemaProperty("OpenAccountResponse", "version", true),
            ]));

        Assert.Contains("OpenAccountRequest.name", message, StringComparison.Ordinal);
        Assert.Contains("OpenAccountResponse.accountId", message, StringComparison.Ordinal);
        Assert.DoesNotContain("version", message, StringComparison.Ordinal);
    }
}
