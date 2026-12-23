namespace ModeratoModule.Domain.Tests.ModeratoArea;

public sealed class ModeratoFeatureRules
{
    [Fact]
    public void ModeratoFeature_is_not_specified_yet()
    {
//#if (isCommand)
        Assert.Fail(
            "ModeratoFeature has no rules yet. Replace this test with the first rule of the ModeratoAggregate as a "
            + "sentence " +
            "(\"A closed account cannot be reopened\"), watch it fail for the right reason, then make it pass. Repeat "
            + "per rule, " +
            "then replace the placeholder error ModeratoAggregateErrors.ModeratoFeatureNotAllowed.");
//#else
        Assert.Fail(
            "ModeratoFeature has no specification yet. Replace this test with what the list contains and in which "
            + "order, " +
            "as a sentence (\"Accounts are listed oldest first\"), watch it fail for the right reason, then make it "
            + "pass.");
//#endif
    }
}
