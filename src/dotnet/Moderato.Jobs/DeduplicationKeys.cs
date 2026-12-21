using Moderato.Context;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Jobs;

/// <summary>
/// The keys handed to <see cref="IJobBackend"/>: <c>&lt;tenant or -&gt;/&lt;job name&gt;/&lt;key&gt;</c> for
/// application keys, <c>&lt;tenant or -&gt;/recurring/&lt;recurring ID&gt;</c> for occurrences. A job name always has a
/// dot, <c>recurring</c>
/// has none, so the two never collide.
/// </summary>
internal static class DeduplicationKeys
{
    private const string HostScope = "-";

    public static string For(IReadOnlyDictionary<string, string> context, string jobName, string key) =>
        $"{(context.TryGetValue(ContextHeaders.TenantId, out var tenant) ? tenant : HostScope)}/{jobName}/{key}";

    public static string ForRecurring(TenantId? tenant, string recurringId) =>
        $"{tenant?.Value ?? HostScope}/recurring/{recurringId}";
}
