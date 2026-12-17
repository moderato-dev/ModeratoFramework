using Moderato.Results;

namespace Moderato.Jobs.Abstractions.Tests;

public sealed class AJobOutcome
{
    private sealed record OrderGoneError(long OrderId) : NotFoundError("shop.order-gone");

    private sealed record OrderChangedError(long OrderId) : ConcurrencyError("shop.order-changed");

    private sealed record UnkindError() : DomainError("shop.unkind");

    [Fact]
    public void Retries_a_concurrency_conflict_by_its_kind()
    {
        var outcome = JobOutcome.From(new OrderChangedError(42));

        Assert.Equal(JobOutcomeKind.Retry, outcome.Kind);
        Assert.Equal(new OrderChangedError(42), outcome.Error);
    }

    [Fact]
    public void Rejects_every_other_kind_and_a_stale_version()
    {
        Assert.Equal(JobOutcomeKind.Rejected, JobOutcome.From(new OrderGoneError(42)).Kind);
        Assert.Equal(JobOutcomeKind.Rejected, JobOutcome.From(new StaleVersionError(3, 4)).Kind);
    }

    [Fact]
    public void Refuses_an_error_without_a_kind() =>
        Assert.Throws<ArgumentException>(() => JobOutcome.From(new UnkindError()));

    [Fact]
    public void Says_explicitly_to_retry_or_to_reject()
    {
        Assert.Equal(JobOutcomeKind.Retry, JobOutcome.Retry(new OrderGoneError(42)).Kind);
        Assert.Equal(JobOutcomeKind.Rejected, JobOutcome.Reject(new OrderChangedError(42)).Kind);
    }

    [Fact]
    public void Succeeds_without_an_error_and_default_is_no_outcome()
    {
        Assert.Equal(JobOutcomeKind.Succeeded, JobOutcome.Succeeded.Kind);
        Assert.Null(JobOutcome.Succeeded.Error);
        Assert.Equal(JobOutcomeKind.None, default(JobOutcome).Kind);
    }

    [Fact]
    public void Describes_itself_with_its_error() =>
        Assert.StartsWith("Rejected(", JobOutcome.Reject(new OrderGoneError(42)).ToString(), StringComparison.Ordinal);
}
