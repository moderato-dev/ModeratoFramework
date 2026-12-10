using Moderato.Results;

namespace Moderato.Messaging.Abstractions.Tests;

public sealed class AMessageOutcome
{
    private sealed record OrderNotFoundError(long OrderId) : DomainError("orders.not-found");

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

        var conflict = saved.Match(() => MessageOutcome.Handled, MessageOutcome.Retry);
        var handled = ok.Match(() => MessageOutcome.Handled, MessageOutcome.Retry);

        Assert.Equal(MessageOutcomeKind.Retry, conflict.Kind);
        Assert.Equal(MessageOutcomeKind.Handled, handled.Kind);
    }

    [Fact]
    public void Describes_its_kind_and_error()
    {
        Assert.Equal("Handled", MessageOutcome.Handled.ToString());
        Assert.StartsWith("Rejected(OrderNotFoundError", MessageOutcome.Reject(new OrderNotFoundError(42)).ToString(), StringComparison.Ordinal);
    }
}
