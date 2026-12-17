namespace Moderato.Jobs;

/// <summary>
/// Whether this host processes the jobs (queued and recurring): registered by the job adapter (in-memory: <c>IsWorkerEnabled</c>;
/// Hangfire: <c>IsServerEnabled</c>). A host that only enqueues leaves them to another host (ADR-0044); the convention tests read it.
/// </summary>
/// <param name="IsEnabled"><see langword="true"/> when the host runs the jobs.</param>
public sealed record JobProcessing(bool IsEnabled);
