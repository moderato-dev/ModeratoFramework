namespace Moderato.Messaging.Abstractions.Tests;

public sealed class ADeliveryResult
{
    [Fact]
    public void Handled_and_duplicate_carry_no_reason()
    {
        Assert.Equal(DeliveryStatus.Handled, DeliveryResult.Handled.Status);
        Assert.Equal(DeliveryStatus.Duplicate, DeliveryResult.Duplicate.Status);
        Assert.Null(DeliveryResult.Handled.Reason);
        Assert.Null(DeliveryResult.Duplicate.Reason);
    }

    [Fact]
    public void No_handler_explains_why_it_is_dead_lettered()
    {
        Assert.Equal(DeliveryStatus.NoHandler, DeliveryResult.NoHandler.Status);
        Assert.NotNull(DeliveryResult.NoHandler.Reason);
    }

    [Fact]
    public void Rejected_carries_the_reason_for_the_dead_letter()
    {
        var result = DeliveryResult.Rejected("orders.not-found");

        Assert.Equal(DeliveryStatus.Rejected, result.Status);
        Assert.Equal("orders.not-found", result.Reason);
    }

    [Fact]
    public void Rejected_needs_a_reason() =>
        Assert.Throws<ArgumentException>(() => DeliveryResult.Rejected(" "));

    [Fact]
    public void Default_is_no_result() => Assert.Equal(DeliveryStatus.None, default(DeliveryResult).Status);
}
