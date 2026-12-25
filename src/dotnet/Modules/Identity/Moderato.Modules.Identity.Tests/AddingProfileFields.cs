using Moderato.Modules.Identity.Infrastructure;

namespace Moderato.Modules.Identity.Tests;

public sealed class AddingProfileFields
{
    [Theory]
    [InlineData("JobTitle")]
    [InlineData("job-title")]
    [InlineData("")]
    public void A_key_is_camel_case(string key) =>
        Assert.Throws<ArgumentException>(() => new AccountPageBuilder().AddProfileField(key, "Job title"));

    [Fact]
    public void A_key_is_added_once()
    {
        var page = new AccountPageBuilder().AddProfileField("jobTitle", "Job title");

        Assert.Throws<ArgumentException>(() => page.AddProfileField("jobTitle", "Function"));
    }
}
