using System.Globalization;
using System.Text.Json;
using Hangfire.Common;

namespace Moderato.Jobs.Hangfire;

/// <summary>
/// Turns a <see cref="JobEnvelope"/> into the arguments of <see cref="HangfireJobRunner.RunAsync"/> and back: four strings,
/// so Hangfire's serializer never sees an application type.
/// </summary>
internal static class HangfireJobArguments
{
    public static Job ToJob(JobEnvelope envelope, string queue) =>
        Job.FromExpression<HangfireJobRunner>(
            runner => runner.RunAsync(
                envelope.Name,
                envelope.ArgsJson,
                JsonSerializer.Serialize(envelope.Context, HangfireJson.Default.IReadOnlyDictionaryStringString),
                envelope.ScheduledFor.ToString("O", CultureInfo.InvariantCulture),
                null,
                CancellationToken.None),
            queue);

    public static JobEnvelope ToEnvelope(string name, string argsJson, string context, string scheduledFor) =>
        new(
            name,
            argsJson,
            JsonSerializer.Deserialize(context, HangfireJson.Default.IReadOnlyDictionaryStringString)
                ?? throw new JsonException("The job context is null."),
            DateTimeOffset.ParseExact(scheduledFor, "O", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind));
}
