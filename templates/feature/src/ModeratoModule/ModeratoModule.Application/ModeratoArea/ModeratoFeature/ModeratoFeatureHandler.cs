using System.Diagnostics.CodeAnalysis;
using ModeratoModule.Application.Contracts.ModeratoArea;
//#if (isCommand)
using Moderato.Results;
using ModeratoModule.Domain.Shared.ModeratoArea;
//#else
using Moderato.Contracts;
//#endif

namespace ModeratoModule.Application.ModeratoArea.ModeratoFeature;

/// <summary>ModeratoFeature: coordinates the use case (convert input, load, call the domain, save). The rules belong in the domain.</summary>
public sealed class ModeratoFeatureHandler
{
//#if (isCommand)
    /// <summary>Runs the use case.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancels the use case.</param>
    /// <returns>The response, or why the use case fails.</returns>
    [SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "Skeleton: the handler gets its repository and TimeProvider when it is implemented.")]
    public Task<Result<ModeratoFeatureResponse, ModeratoFeatureError>> HandleAsync(ModeratoFeatureRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        throw new NotImplementedException("ModeratoFeature is specified by ModeratoFeatureRules and ModeratoFeatureOverHttp: make them pass.");
    }
//#else
    /// <summary>Reads a page.</summary>
    /// <param name="query">Filter and paging.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The page.</returns>
    [SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "Skeleton: the handler gets its read store when it is implemented.")]
    public Task<PagedResult<ModeratoFeatureItem>> HandleAsync(ModeratoFeatureQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        cancellationToken.ThrowIfCancellationRequested();
        throw new NotImplementedException("ModeratoFeature is specified by ModeratoFeatureRules and ModeratoFeatureOverHttp: make them pass.");
    }
//#endif
}
