using Moderato.Results;

namespace Moderato.Messaging.Abstractions.Tests;

public sealed class AMessageOutcome
{
    private sealed record OrderNotFoundError(long OrderId) : NotFoundError("orders.not-found");

    private sealed record OrderNotPendingError(long OrderId) : StateConflictError("orders.not-pending");

    private sealed record KindlessError() : DomainError("tests.kindless");

    private union RecordPaymentError(OrderNotFoundError, OrderNotPendingError, ConcurrencyConflictError);

    [Fact]
    public void Handled_carries_no_error()
    {
        var outcome = MessageOutcome.Handled;

        Assert.Equal(MessageOutcomeKind.Handled, outcome.Kind);
        Assert.Null(outcome.Error);
    }

    [Fact]
    public void Retry_carries_the_retryable_error()
    {
        var outcome = MessageOutcome.Retry(new ConcurrencyConflictError());

        Assert.Equal(MessageOutcomeKind.Retry, outcome.Kind);
        Assert.IsType<ConcurrencyConflictError>(outcome.Error);
    }

    [Fact]
    public void Reject_carries_the_permanent_error()
    {
        var outcome = MessageOutcome.Reject(new OrderNotFoundError(42));

        Assert.Equal(MessageOutcomeKind.Rejected, outcome.Kind);
        Assert.Equal(new OrderNotFoundError(42), outcome.Error);
    }

    [Fact]
    public void From_retries_a_Concurrency_error()
    {
        RecordPaymentError error = new ConcurrencyConflictError();

        var outcome = MessageOutcome.From(error);

        Assert.Equal(MessageOutcomeKind.Retry, outcome.Kind);
        Assert.IsType<ConcurrencyConflictError>(outcome.Error);
    }

    [Fact]
    public void From_rejects_every_other_kind()
    {
        Assert.Equal(MessageOutcomeKind.Rejected, MessageOutcome.From(new OrderNotFoundError(42)).Kind);
        Assert.Equal(
            MessageOutcomeKind.Rejected,
            MessageOutcome.From((RecordPaymentError)new OrderNotPendingError(42)).Kind);
    }

    [Fact]
    public void From_refuses_an_error_without_a_kind_and_names_the_rule() =>
        Assert.Contains(
            "MOD0107",
            Assert.Throws<ArgumentException>(() => MessageOutcome.From(new KindlessError())).Message,
            StringComparison.Ordinal);

    [Fact]
    public void From_rejects_a_stale_version_because_a_retry_reads_the_same_expected_version()
    {
        var outcome = MessageOutcome.From(new StaleVersionError(Expected: 3, Actual: 5));

        Assert.Equal(MessageOutcomeKind.Rejected, outcome.Kind);
    }

    [Fact]
    public void Default_is_no_valid_outcome()
    {
        MessageOutcome outcome = default;

        Assert.Equal(MessageOutcomeKind.None, outcome.Kind);
    }

    [Fact]
    public void Is_built_from_a_save_result_with_match()
    {
        Result<ConcurrencyConflictError> saved = new ConcurrencyConflictError();
        Result<ConcurrencyConflictError> ok = Result.Ok();

        var conflict = saved.Match(
            success: () => MessageOutcome.Handled,
            failure: MessageOutcome.Retry
        );
        var handled = ok.Match(
            success: () => MessageOutcome.Handled,
            failure: MessageOutcome.Retry
        );

        Assert.Equal(MessageOutcomeKind.Retry, conflict.Kind);
        Assert.Equal(MessageOutcomeKind.Handled, handled.Kind);
    }

    [Fact]
    public void Describes_its_kind_and_error()
    {
        Assert.Equal("Handled", MessageOutcome.Handled.ToString());
        Assert.StartsWith(
            "Rejected(OrderNotFoundError",
            MessageOutcome.Reject(new OrderNotFoundError(42)).ToString(),
            StringComparison.Ordinal);
    }
}
