namespace Moderato.Context;

/// <summary>The names people read of the users of the scope's tenant (or app), for a screen that knows only their IDs,
/// such as the audit log. The identity module registers it; an app that keeps its users elsewhere registers its own.
/// It checks no permission.</summary>
public interface IUserNames
{
    /// <summary>The name per user ID (<see cref="ICurrentUser.UserId"/>); an unknown ID is left out.</summary>
    ValueTask<IReadOnlyDictionary<string, string>> FindAsync(
        IReadOnlyCollection<string> userIds,
        CancellationToken cancellationToken);

    /// <summary>The first users, by name, whose name contains the text; an empty text finds everyone.</summary>
    ValueTask<IReadOnlyList<UserName>> SearchAsync(string search, int maxCount, CancellationToken cancellationToken);
}

/// <summary>A user as people read it.</summary>
/// <param name="UserId">The ID.</param>
/// <param name="Name">The name.</param>
public sealed record UserName(string UserId, string Name);
