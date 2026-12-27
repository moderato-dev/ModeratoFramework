using Catalog.Application.Contracts.Halls.Requests;
using Catalog.Application.Contracts.Halls.Responses;
using Catalog.Domain.Halls;
using Catalog.Domain.Shared.Halls.Errors;
using Moderato.Auditing.Abstractions;
using Moderato.Contracts;
using Moderato.Results;

namespace Catalog.Application.Halls;

public sealed class CreateHallHandler(
    IHallRepository halls,
    TimeProvider time,
    IAuditScopeFactory audits
) : ICommandHandler<CreateHallRequest, Result<CreateHallResponse, CreateHallError>>
{
    public async Task<Result<CreateHallResponse, CreateHallError>> HandleAsync(
        CreateHallRequest command,
        CancellationToken cancellationToken)
    {
        var name = HallName.Create(command.Name);
        if (name.IsFailure)
            return name.Failure;

        var layout = HallLayout.Create(command.Zones.ToZones());
        if (layout.IsFailure)
            return layout.Failure;

        var hall = Hall.Create(name.Value, layout.Value, time);
        using var audit = audits.Begin("audit.halls.created", ("hallName", hall.Name.Value));

        var saved = await halls.SaveAsync(hall, cancellationToken);
        return saved.IsFailure
            ? throw new InvalidOperationException("A new hall cannot conflict: its ID is new.")
            : new CreateHallResponse { HallId = hall.Id };
    }
}
