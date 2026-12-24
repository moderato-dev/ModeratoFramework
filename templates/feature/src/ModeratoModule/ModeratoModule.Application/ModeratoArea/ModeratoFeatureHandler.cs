using System.Diagnostics.CodeAnalysis;
using ModeratoModule.Application.Contracts.ModeratoArea;
//#if (isPage)
using Moderato.Contracts;
//#else
using Moderato.Results;
//#endif
//#if (isGet)
using ModeratoModule.Domain.Shared;
//#endif
//#if (!isPage)
using ModeratoModule.Domain.Shared.ModeratoArea.Errors;
//#endif

namespace ModeratoModule.Application.ModeratoArea;

public sealed class ModeratoFeatureHandler
{
//#if (isCommand)
    [SuppressMessage("Performance", "CA1822:Mark members as static",
        Justification = "Skeleton: the handler gets its repository and TimeProvider when it is implemented.")]
    public Task<Result<ModeratoFeatureResponse, ModeratoFeatureError>> HandleAsync(
        ModeratoFeatureRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        throw new NotImplementedException(
            "ModeratoFeature is specified by ModeratoFeatureRules and ModeratoFeatureOverHttp: make them pass.");
    }
//#elseif (isGet)
    [SuppressMessage("Performance", "CA1822:Mark members as static",
        Justification = "Skeleton: the handler gets its repository when it is implemented.")]
    public Task<Result<ModeratoFeatureResponse, ModeratoAggregateErrors.NotFound>> HandleAsync(
        ModeratoAggregateId moderatoAggregateId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        throw new NotImplementedException(
            "ModeratoFeature is specified by ModeratoFeatureOverHttp: make it pass.");
    }
//#else
    [SuppressMessage("Performance", "CA1822:Mark members as static",
        Justification = "Skeleton: the handler gets its read store when it is implemented.")]
    public Task<PagedResult<ModeratoFeatureItem>> HandleAsync(
        ModeratoFeatureQuery query,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        throw new NotImplementedException(
            "ModeratoFeature is specified by ModeratoFeatureOverHttp: make it pass.");
    }
//#endif
}
