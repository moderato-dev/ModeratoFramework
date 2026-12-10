namespace Moderato.Jobs.Abstractions.Tests;

public sealed class APermanentJobFailure
{
    [Fact]
    public void Keeps_the_reason_and_the_cause()
    {
        var cause = new InvalidOperationException("hold not found");

        var failure = new PermanentJobFailureException("The hold no longer exists.", cause);

        Assert.Equal("The hold no longer exists.", failure.Message);
        Assert.Same(cause, failure.InnerException);
    }
}
