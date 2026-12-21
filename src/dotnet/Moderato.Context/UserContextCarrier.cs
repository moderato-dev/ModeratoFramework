using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Context;

/// <summary>Carries the user ID of <see cref="ICurrentUser"/>; never a token.</summary>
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
    }

    public IDisposable Restore(IReadOnlyDictionary<string, string> headers, IServiceProvider scope)
    {
        if (headers.TryGetValue(ContextHeaders.UserId, out var userId))
        {
            scope.GetRequiredService<CurrentUserAccessor>().Set(userId);
        }

        return NoRestore.Instance;
    }
}
