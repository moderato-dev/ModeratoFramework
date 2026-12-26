using Moderato.Modules.Platform.Application;

namespace Moderato.Modules.Platform.Tests;

public sealed class ErrorSummaries
{
    [Theory]
    [InlineData("Rejected: field 'iban' has value 'BE68'", "Rejected")]
    [InlineData("Sending mail 'app.welcome' failed (IOException).", "Sending mail")]
    [InlineData("Dead after attempt 3", "Dead after attempt 3")]
    [InlineData(
        "catalog.catalog.receipt-asked.v1: catalog.printer-offline: Printer 'p1' is offline.",
        "catalog.printer-offline")]
    [InlineData("System.FormatException: jan@example.com: not valid", "System.FormatException")]
    [InlineData("Moderato.Outbox.RelayException: jan@example.com: not sent", "Moderato.Outbox.RelayException")]
    [InlineData("", "Failed")]
    [InlineData("\"BE68\" is not valid", "Failed")]
    public void The_summary_is_cut_before_any_quoted_or_detailed_part(string error, string expected) =>
        Assert.Equal(expected, ErrorSummary.Of(error));
}
