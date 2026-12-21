namespace Moderato.AspNetCore.Endpoints.Tests;

/// <summary>
/// Header metadata: packages declare the headers of an endpoint; the OpenAPI document reads them without knowing the
/// package.
/// </summary>
public sealed class DeclaringHeaders
{
    [Fact]
    public void A_response_header_names_the_statuses_that_carry_it()
    {
        var header = new ResponseHeaderMetadata("Retry-After", "Seconds to wait.", 409, 429);

        Assert.Equal(("Retry-After", "Seconds to wait."), (header.HeaderName, header.Description));
        Assert.Equal([409, 429], header.StatusCodes);
    }

    [Fact]
    public void A_response_header_without_statuses_is_on_every_success_response() =>
        Assert.Empty(new ResponseHeaderMetadata("ETag", "The version.").StatusCodes);
}
