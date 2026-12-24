using Moderato.Settings.Abstractions;

namespace Moderato.Modules.Settings.Application;

internal interface ISettingCorrectionStore
{
    // The last requested first: its choice counts for every value that does not fit now.
    Task<IReadOnlyList<PendingCorrection>> FindPendingAsync(CancellationToken cancellationToken);

    Task CompleteAsync(string id, CancellationToken cancellationToken);
}

// Limit: what a migration says fits. The host that corrects may still run the previous version, with the old limit.
internal sealed record PendingCorrection(
    string Id,
    string Key,
    SettingCorrection Correction,
    string? Limit,
    string? RequestedBy
);
