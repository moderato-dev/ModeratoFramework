namespace Moderato.Auditing.Primitives.Tests;

public sealed class TheAuditLevels
{
    [Fact]
    public void Build_on_each_other_from_off_to_reads() =>
        Assert.True(
            AuditLevel.Off < AuditLevel.Basic && AuditLevel.Basic < AuditLevel.Full
                && AuditLevel.Full < AuditLevel.Reads);
}
