using System.Net;

namespace Moderato.Http.Tests;

/// <summary>The fake network: answers from a script, records what it was sent.</summary>
internal sealed class ScriptedHandler : HttpMessageHandler
{
    private readonly Queue<Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>> _script = new();
    private Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _fallback =
        (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));

    private int _hanging;

    public List<HttpRequestMessage> Requests { get; } = [];

    public List<Dictionary<string, string>> Headers { get; } = [];

    public int Attempts => Requests.Count;

    /// <summary>An attempt hangs and is not cancelled yet.</summary>
    public bool HasHangingAttempt => Volatile.Read(ref _hanging) > 0;

    public ScriptedHandler Then(HttpStatusCode status)
    {
        _script.Enqueue((_, _) => Task.FromResult(new HttpResponseMessage(status)));
        return this;
    }

    public ScriptedHandler ThenThrow(Exception exception)
    {
        _script.Enqueue((_, _) => Task.FromException<HttpResponseMessage>(exception));
        return this;
    }

    /// <summary>The attempt never answers; only its cancellation ends it.</summary>
    public ScriptedHandler ThenHang()
    {
        _script.Enqueue(HangAsync);
        return this;
    }

    /// <summary>Every attempt after the script never answers; only its cancellation ends it.</summary>
    public ScriptedHandler OtherwiseHang()
    {
        _fallback = HangAsync;
        return this;
    }

    public ScriptedHandler Otherwise(HttpStatusCode status)
    {
        _fallback = (_, _) => Task.FromResult(new HttpResponseMessage(status));
        return this;
    }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        Requests.Add(request);
        Headers.Add(
            request.Headers.ToDictionary(
                header => header.Key,
                header => string.Join(",", header.Value),
                StringComparer.OrdinalIgnoreCase));
        var next = _script.Count > 0 ? _script.Dequeue() : _fallback;
        return next(request, cancellationToken);
    }

    private async Task<HttpResponseMessage> HangAsync(HttpRequestMessage request, CancellationToken token)
    {
        Interlocked.Increment(ref _hanging);
        // Runs inside the clock step that cancels the attempt. Never disposed: the delay's continuation can run inside
        // that same cancellation and would remove the registration before its turn.
        _ = token.Register(() => Interlocked.Decrement(ref _hanging));
        await Task.Delay(Timeout.InfiniteTimeSpan, token);
        return new HttpResponseMessage(HttpStatusCode.OK);
    }
}
