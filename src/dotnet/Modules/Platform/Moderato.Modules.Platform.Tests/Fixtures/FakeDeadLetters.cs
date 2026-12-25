using Moderato.Jobs.Abstractions;
using Moderato.Messaging.Abstractions;

namespace Moderato.Modules.Platform.Tests.Fixtures;

public sealed class FakeDeadLetters : IDeadLetters
{
    public const string SecretBody = """{"iban":"BE68539007547034"}""";
    public const string Error = "Rejected: field 'iban' has value 'BE68539007547034'";

    private readonly Lock _lock = new();
    private readonly List<string> _dead = ["message-1"];

    private readonly List<string> _replayed = [];

    public IReadOnlyList<string> Replayed => _replayed;

    public Task<IReadOnlyList<DeadLetterEntry>> ListAsync(int take, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult<IReadOnlyList<DeadLetterEntry>>(
                [
                    .. _dead.Select(
                        id => new DeadLetterEntry(
                            id,
                            "payments.payment-succeeded.v1",
                            new DateTimeOffset(2026, 12, 25, 9, 0, 0, TimeSpan.Zero),
                            Error,
                            3,
                            "payments",
                            "0193f000-0000-7000-8000-00000000000a"))
                ]);
        }
    }

    public Task<DeadLetterContent?> GetContentAsync(string id, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult(_dead.Contains(id) ? new DeadLetterContent(id, SecretBody) : null);
        }
    }

    public Task<bool> ReplayAsync(string id, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            if (!_dead.Remove(id))
                return Task.FromResult(false);

            _replayed.Add(id);
            return Task.FromResult(true);
        }
    }

    public Task<bool> DiscardAsync(string id, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult(_dead.Remove(id));
        }
    }
}

public sealed class FakeDeadJobs : IDeadJobs
{
    public Task<IReadOnlyList<DeadJobEntry>> ListAsync(int take, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<DeadJobEntry>>(
            [
                new DeadJobEntry(
                    "job-7",
                    "mail.send-mail",
                    new DateTimeOffset(2026, 12, 25, 8, 0, 0, TimeSpan.Zero),
                    "Dead after attempt 3",
                    3,
                    "mail",
                    null)
            ]);

    public Task<DeadJobContent?> GetContentAsync(string id, CancellationToken cancellationToken) =>
        Task.FromResult<DeadJobContent?>(id == "job-7" ? new DeadJobContent(id, """{"to":"a@b.c"}""") : null);

    public Task<bool> ReplayAsync(string id, CancellationToken cancellationToken) => Task.FromResult(id == "job-7");

    public Task<bool> DiscardAsync(string id, CancellationToken cancellationToken) => Task.FromResult(id == "job-7");
}
