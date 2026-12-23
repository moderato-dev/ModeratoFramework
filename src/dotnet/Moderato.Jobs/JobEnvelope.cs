namespace Moderato.Jobs;

/// <summary>
/// A job as an adapter stores it: strings only, so an adapter's serializer never sees application types. Created by the
/// runtime when a job is scheduled; handed back unchanged to <see cref="IJobExecutor.ExecuteAsync"/>.
/// </summary>
/// <param name="Name">The registered job name (<c>reservations.expire-hold</c>).</param>
/// <param name="ArgsJson">The arguments as JSON.</param>
/// <param name="Context">The captured context headers (<c>Moderato.Context.ContextHeaders</c>): tenant, trace, user,
/// culture, audit scope.</param>
/// <param name="ScheduledFor">When the job is due: enqueue time, requested run time or recurring occurrence.</param>
public sealed record JobEnvelope(
    string Name,
    string ArgsJson,
    IReadOnlyDictionary<string, string> Context,
    DateTimeOffset ScheduledFor
);
