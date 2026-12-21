using System.Diagnostics.CodeAnalysis;
using ModeratoModule.Application.Contracts.ModeratoArea;
//#if (isCommand)
using Moderato.Results;
using ModeratoModule.Domain.Shared.ModeratoArea.Errors;
//#else
using Moderato.Contracts;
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
//#else
    [SuppressMessage("Performance", "CA1822:Mark members as static",
        Justification = "Skeleton: the handler gets its read store when it is implemented.")]
    public Task<PagedResult<ModeratoFeatureItem>> HandleAsync(
        ModeratoFeatureQuery query,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        throw new NotImplementedException(
            "ModeratoFeature is specified by ModeratoFeatureRules and ModeratoFeatureOverHttp: make them pass.");
    }
//#endif
}
