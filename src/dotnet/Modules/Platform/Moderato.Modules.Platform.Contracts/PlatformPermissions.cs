namespace Moderato.Modules.Platform.Contracts;

/// <summary>The platform module's permissions, one per action: give them to platform roles only. Seeing the content of
/// a dead letter is a permission of its own, apart from the list.</summary>
public static class PlatformPermissions
{
    /// <summary>List the dead letters: type, time, error, attempts, source and tenant; never the content.</summary>
    public const string DeadLettersRead = "platform.dead-letters.read";

    /// <summary>See the content of a dead letter (the message or the job arguments, the full error). Every view is in
    /// the audit.</summary>
    public const string DeadLettersContent = "platform.dead-letters.content";

    /// <summary>Deliver a dead message or run a dead job again. A critical action: only a person, in the app.</summary>
    public const string DeadLettersReplay = "platform.dead-letters.replay";

    /// <summary>Remove a dead message or job for good. A critical action: only a person, in the app.</summary>
    public const string DeadLettersDiscard = "platform.dead-letters.discard";

    /// <summary>Every permission of the module: what the module registers.</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        DeadLettersRead,
        DeadLettersContent,
        DeadLettersReplay,
        DeadLettersDiscard,
    ];
}
