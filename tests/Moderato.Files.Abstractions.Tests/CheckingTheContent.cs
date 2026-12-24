using System.Text;
using Xunit;

namespace Moderato.Files.Abstractions.Tests;

public sealed class CheckingTheContent
{
    private static readonly FileType Csv = new("text/csv", "csv");
    private static readonly FileType Mp4 = new("video/mp4", "mp4") { Signatures = ["?? ?? ?? ?? 66 74 79 70"] };

    public static TheoryData<FileType, string, bool> Content => new()
    {
        { FileType.Pdf, "%PDF-1.7", true },
        { FileType.Pdf, "%PD", false },
        { FileType.Pdf, " %PDF-1.7", false },
        { FileType.Png, "\u0089PNG\r\n\u001a\n", true },
        { FileType.Jpeg, "\u00ff\u00d8\u00ff\u00e0", true },
        { FileType.Webp, "RIFF1234WEBPVP8 ", true },
        { FileType.Webp, "RIFF1234WAVEfmt ", false },
        { FileType.Docx, "PK\u0003\u0004", true },
        { FileType.Xlsx, "%PDF-1.7", false },
        { Mp4, "\0\0\0\u0020ftypisom", true },
        { Mp4, "MZ\u0090\0", false },
        { Csv, "name;price", true },
        { Csv, "MZ;price", true },
        { Csv, "MZ\u0090\0\u0003", false },
        { Csv, "\u007fELF", false },
        { Csv, "%PDF-1.7", false },
    };

    [Theory]
    [MemberData(nameof(Content))]
    public void Only_content_of_the_type_fits(FileType type, string start, bool isAccepted) =>
        Assert.Equal(isAccepted, type.Fits(Encoding.Latin1.GetBytes(start)));

    [Theory]
    [InlineData("")]
    [InlineData("255044")]
    [InlineData("25 5")]
    [InlineData("zz")]
    public void A_signature_is_written_in_hexadecimal_bytes(string signature) =>
        Assert.Throws<ArgumentException>(() => new FileType("text/x", "x") { Signatures = [signature] });
}
