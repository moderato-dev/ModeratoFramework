//#if (isPage)
using ModeratoModule.Application.Contracts.ModeratoArea.Queries;
//#endif
//#if (isCommand)
using ModeratoModule.Application.Contracts.ModeratoArea.Requests;
//#endif
using ModeratoModule.Application.Contracts.ModeratoArea.Responses;
//#if (isGet)
using ModeratoModule.Domain.Shared;
//#endif
//#if (!isPage)
using ModeratoModule.Domain.Shared.ModeratoArea.Errors;
//#endif
//#if (isCommand)
using Moderato.Auditing.Abstractions;
//#endif
using Moderato.Contracts;
//#if (!isPage)
using Moderato.Results;
//#endif

namespace ModeratoModule.Application.ModeratoArea;

//#if (isCommand)
public sealed class ModeratoFeatureHandler(
    IAuditScopeFactory audits
) : ICommandHandler<ModeratoFeatureRequest, Result<ModeratoFeatureResponse, ModeratoFeatureError>>
{
    public Task<Result<ModeratoFeatureResponse, ModeratoFeatureError>> HandleAsync(
        ModeratoFeatureRequest command,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Right before the save, with the values its text uses, from the loaded aggregate.
        using var audit = audits.Begin("audit.moderato-area.moderato-feature");

        throw new NotImplementedException(
            "ModeratoFeature is specified by ModeratoFeatureRules and ModeratoFeatureOverHttp: make them pass.");
    }
}
//#elseif (isGet)
public sealed record ModeratoFeatureQuery(
    ModeratoAggregateId ModeratoAggregateId
) : IQuery<Result<ModeratoFeatureResponse, ModeratoAggregateErrors.NotFound>>;

public sealed class ModeratoFeatureHandler
    : IQueryHandler<ModeratoFeatureQuery, Result<ModeratoFeatureResponse, ModeratoAggregateErrors.NotFound>>
{
    public Task<Result<ModeratoFeatureResponse, ModeratoAggregateErrors.NotFound>> HandleAsync(
        ModeratoFeatureQuery query,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        throw new NotImplementedException(
            "ModeratoFeature is specified by ModeratoFeatureOverHttp: make it pass.");
    }
}
//#else
public sealed class ModeratoFeatureHandler : IQueryHandler<ModeratoFeatureQuery, PagedResult<ModeratoFeatureItem>>
{
    public Task<PagedResult<ModeratoFeatureItem>> HandleAsync(
        ModeratoFeatureQuery query,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        throw new NotImplementedException(
            "ModeratoFeature is specified by ModeratoFeatureOverHttp: make it pass.");
    }
}
//#endif
