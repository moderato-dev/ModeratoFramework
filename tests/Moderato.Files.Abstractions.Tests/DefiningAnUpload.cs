using System.Globalization;
using Xunit;

namespace Moderato.Files.Abstractions.Tests;

public sealed class DefiningAnUpload
{
    [Fact]
    public void Sizes_are_written_in_binary_units()
    {
        Assert.Equal(2_048, 2.Kilobytes);
        Assert.Equal(10_485_760, 10.Megabytes);
        Assert.Equal(5_368_709_120, 5.Gigabytes);
    }

    [Theory]
    [InlineData("plan.PDF", "pdf")]
    [InlineData("plan.v2.png", "png")]
    [InlineData("plan", "")]
    public void The_extension_is_the_last_one_in_lower_case(string fileName, string extension) =>
        Assert.Equal(extension, FileType.ExtensionOf(fileName));

    [Fact]
    public void An_owner_id_is_the_same_text_in_every_culture()
    {
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("sv-SE");   // writes a negative number with another minus sign
        try
        {
            Assert.Equal(new FileOwner("event", "-42"), FileOwner.Of("event", -42L));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }
}
