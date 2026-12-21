using System.Net;

namespace Moderato.Http.Tests;

/// <summary>The fake network: answers from a script, records what it was sent.</summary>
internal sealed class ScriptedHandler : HttpMessageHandler
{
    private readonly Queue<Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>> _script = new();
    private Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _fallback =
        (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));

    public List<HttpRequestMessage> Requests { get; } = [];

    public List<Dictionary<string, string>> Headers { get; } = [];

    public int Attempts => Requests.Count;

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
        _script.Enqueue(async (_, token) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        return this;
    }

    /// <summary>Every attempt after the script never answers; only its cancellation ends it.</summary>
    public ScriptedHandler OtherwiseHang()
    {
        _fallback = async (_, token) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return new HttpResponseMessage(HttpStatusCode.OK);
        };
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
}
