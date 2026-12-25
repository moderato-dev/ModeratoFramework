using Azure.Messaging.ServiceBus;

namespace Moderato.Messaging.AzureServiceBus.Tests;

public sealed class ReadingDeadLetters
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Finds_a_dead_letter_behind_more_than_one_batch_and_releases_all_others()
    {
        var receiver = new FakeDeadLetterBox(count: 250);

        var found = await ServiceBusDeadLetters.ReceiveAsync(receiver, sequence: 250, Token);

        Assert.Equal(250, found?.SequenceNumber);
        Assert.Equal(249, receiver.Abandoned.Count);
        Assert.DoesNotContain(250, receiver.Abandoned);
    }

    [Fact]
    public async Task Finds_nothing_in_an_exhausted_queue_and_releases_everything()
    {
        var receiver = new FakeDeadLetterBox(count: 130);

        Assert.Null(await ServiceBusDeadLetters.ReceiveAsync(receiver, sequence: 999, Token));
        Assert.Equal(130, receiver.Abandoned.Count);
    }

    [Fact]
    public async Task Releases_the_locked_messages_when_the_receive_fails()
    {
        var receiver = new FakeDeadLetterBox(count: 250) { FailFromRound = 2 };

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => ServiceBusDeadLetters.ReceiveAsync(receiver, sequence: 250, Token));

        Assert.Equal(100, receiver.Abandoned.Count);
    }

    // Like the broker: a locked message is not delivered again until it is abandoned.
    private sealed class FakeDeadLetterBox(
        int count
    ) : ServiceBusReceiver
    {
        private readonly List<long> _available = [.. Enumerable.Range(1, count).Select(i => (long)i)];
        private int _round;

        public int FailFromRound { get; init; } = int.MaxValue;

        public List<long> Abandoned { get; } = [];

        public override Task<IReadOnlyList<ServiceBusReceivedMessage>> ReceiveMessagesAsync(
            int maxMessages,
            TimeSpan? maxWaitTime = null,
            CancellationToken cancellationToken = default)
        {
            if (++_round >= FailFromRound)
            {
                throw new InvalidOperationException("The connection dropped.");
            }

            var batch = _available.Take(maxMessages).ToList();
            _available.RemoveRange(0, batch.Count);
            return Task.FromResult<IReadOnlyList<ServiceBusReceivedMessage>>(
                [.. batch.Select(s => ServiceBusModelFactory.ServiceBusReceivedMessage(sequenceNumber: s))]);
        }

        public override Task AbandonMessageAsync(
            ServiceBusReceivedMessage message,
            IDictionary<string, object>? propertiesToModify = null,
            CancellationToken cancellationToken = default)
        {
            Abandoned.Add(message.SequenceNumber);
            return Task.CompletedTask;
        }
    }
}
