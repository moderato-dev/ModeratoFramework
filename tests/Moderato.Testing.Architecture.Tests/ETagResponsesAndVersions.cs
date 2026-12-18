using Xunit;

namespace Moderato.Testing.Architecture.Tests;

public sealed class ETagResponsesAndVersions
{
    [Fact]
    public void Responses_with_a_version_conform() =>
        ApiConventions.ETagResponsesCarryAVersion([new ETagResponse("GET /accounts/{accountId} 200", true)]);

    [Fact]
    public void Every_response_with_an_ETag_and_no_version_is_listed()
    {
        var message = Fixtures.Violations.Of(() => ApiConventions.ETagResponsesCarryAVersion(
            [
                new ETagResponse("GET /accounts/{accountId} 200", false),
                new ETagResponse("GET /customers/{customerId} 200", true),
            ]));

        Assert.Contains("GET /accounts/{accountId} 200", message, StringComparison.Ordinal);
        Assert.DoesNotContain("customers", message, StringComparison.Ordinal);
    }
}
