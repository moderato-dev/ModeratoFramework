using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Context;

internal sealed class UserContextCarrier(
    ICurrentUser currentUser
) : IContextCarrier
{
    public void Capture(IDictionary<string, string> headers)
    {
        if (currentUser.UserId is { } userId)
        {
            headers[ContextHeaders.UserId] = userId;
        }

        if (currentUser.SystemActor is { } actor)
        {
            headers[ContextHeaders.SystemActor] = actor;
        }

        if (currentUser.TriggeredByUserId is { } triggeredBy)
        {
            headers[ContextHeaders.TriggeredByUserId] = triggeredBy;
        }
    }

    public IDisposable Restore(IReadOnlyDictionary<string, string> headers, IServiceProvider scope)
    {
        var triggeredBy = headers.GetValueOrDefault(ContextHeaders.TriggeredByUserId);
        if (headers.TryGetValue(ContextHeaders.SystemActor, out var actor))
        {
            scope.GetRequiredService<CurrentUserAccessor>().Restore(actor, triggeredBy);
        }
        else if (headers.TryGetValue(ContextHeaders.UserId, out var userId))
        {
            scope.GetRequiredService<CurrentUserAccessor>().Set(userId);
        }
        else if (triggeredBy is not null)
        {
            scope.GetRequiredService<CurrentUserAccessor>().TriggeredBy(triggeredBy);
        }

        return NoRestore.Instance;
    }
}
