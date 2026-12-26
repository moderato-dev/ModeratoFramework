using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Context;

internal sealed class OriginContextCarrier(
    ICurrentOrigin currentOrigin
) : IContextCarrier
{
    public void Capture(IDictionary<string, string> headers)
    {
        var origin = currentOrigin.Origin;
        Add(headers, ContextHeaders.OriginApplication, origin.Application);
        Add(headers, ContextHeaders.OriginChannel, origin.Channel);
        Add(headers, ContextHeaders.OriginSessionId, origin.SessionId);
        Add(headers, ContextHeaders.OriginUnitId, origin.UnitId?.ToString("D"));
        Add(headers, ContextHeaders.OriginActingForUserId, origin.ActingForUserId);
    }

    public IDisposable Restore(IReadOnlyDictionary<string, string> headers, IServiceProvider scope)
    {
        scope.GetRequiredService<CurrentOriginAccessor>().Set(new WorkOrigin
        {
            Application = headers.GetValueOrDefault(ContextHeaders.OriginApplication),
            Channel = headers.GetValueOrDefault(ContextHeaders.OriginChannel),
            SessionId = headers.GetValueOrDefault(ContextHeaders.OriginSessionId),
            UnitId = headers.TryGetValue(ContextHeaders.OriginUnitId, out var unit) ? Guid.ParseExact(unit, "D") : null,
            ActingForUserId = headers.GetValueOrDefault(ContextHeaders.OriginActingForUserId),
        });
        return NoRestore.Instance;
    }

    private static void Add(IDictionary<string, string> headers, string name, string? value)
    {
        if (value is not null)
            headers[name] = value;
    }
}
