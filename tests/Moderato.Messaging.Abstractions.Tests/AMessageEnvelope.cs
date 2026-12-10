namespace Moderato.Messaging.Abstractions.Tests;

public sealed class AMessageEnvelope
{
    [Fact]
    public void Has_no_headers_and_no_partition_key_unless_given()
    {
        var envelope = new MessageEnvelope
        {
            MessageId = Guid.CreateVersion7(),
            Type = "orders.order-paid.v1",
            Source = "orders",
            OccurredAt = new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero),
            Body = "{}"u8.ToArray(),
        };

        Assert.Empty(envelope.Headers);
        Assert.Null(envelope.PartitionKey);
    }

    [Fact]
    public void Send_failure_is_transient_unless_marked_permanent()
    {
        var id = Guid.CreateVersion7();

        Assert.False(new SendFailure(id, "broker busy").IsPermanent);
        Assert.True(new SendFailure(id, "too large", IsPermanent: true).IsPermanent);
    }
}
