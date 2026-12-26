using Moderato.Context;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Jobs;

// A job name always has a dot, "recurring" has none: the two kinds of key never collide.
internal static class DeduplicationKeys
{
    private const string HostScope = "-";

    public static string For(IReadOnlyDictionary<string, string> context, string jobName, string key) =>
        $"{(context.TryGetValue(ContextHeaders.TenantId, out var tenant) ? tenant : HostScope)}/{jobName}/{key}";

    public static string ForRecurring(TenantId? tenant, string recurringId) =>
        $"{tenant?.ToString() ?? HostScope}/recurring/{recurringId}";
}
