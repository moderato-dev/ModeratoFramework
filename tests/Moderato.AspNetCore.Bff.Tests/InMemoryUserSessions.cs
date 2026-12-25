namespace Moderato.AspNetCore.Bff.Tests;

internal sealed class InMemoryUserSessions(
    TimeProvider time
) : IUserSessions
{
    private readonly List<(NewUserSession New, UserSession Session)> _sessions = [];

    // Every session, the oldest first.
    public IReadOnlyList<(NewUserSession New, UserSession Session)> All
    {
        get
        {
            lock (_sessions)
                return [.. _sessions];
        }
    }

    public Task<bool> StartAsync(NewUserSession session, CancellationToken ct)
    {
        lock (_sessions)
        {
            var now = time.GetUtcNow();
            _sessions.Add((session, new UserSession(
                Guid.CreateVersion7(now),
                session.SessionId,
                session.Scheme,
                now,
                now,
                IsOpen: true)
            {
                UserAgent = session.UserAgent,
                IpAddress = session.IpAddress,
            }));
        }

        return Task.FromResult(true);
    }

    public Task<bool> ContinueAsync(string sessionId, DateTimeOffset expiresAt, CancellationToken ct) =>
        Task.FromResult(All.Any(kept => kept.Session.SessionId == sessionId && kept.Session.IsOpen));

    public Task EndAsync(IReadOnlyCollection<string> sessionIds, CancellationToken ct)
    {
        lock (_sessions)
        {
            for (var i = 0; i < _sessions.Count; i++)
            {
                if (sessionIds.Contains(_sessions[i].Session.SessionId))
                    _sessions[i] = (_sessions[i].New, _sessions[i].Session with { IsOpen = false });
            }
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<UserSession>> ListAsync(string userId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<UserSession>>(
        [
            .. All.Where(kept => kept.New.UserId == userId).Select(kept => kept.Session).Reverse(),
        ]);
}
