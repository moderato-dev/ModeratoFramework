namespace Catalog.Application.Performances.Jobs;

/// <summary>
/// Arguments of <see cref="CompletePastPerformancesJob"/>: none (recurring, per tenant; the tenant is in the context).
/// </summary>
public sealed record CompletePastPerformancesArgs;
