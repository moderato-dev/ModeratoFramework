using Catalog.Application.Contracts.Performances.Requests;
using Catalog.Application.Contracts.Performances.Responses;
using Catalog.Domain.Halls;
using Catalog.Domain.Performances;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Moderato.Auditing.Abstractions;
using Moderato.Contracts;
using Moderato.Results;

namespace Catalog.Application.Performances;

public sealed record SetPriceListCommand(
    PerformanceId PerformanceId,
    SetPriceListRequest Request,
    long ExpectedVersion
);

public sealed class SetPriceListHandler(
    IPerformanceRepository performances,
    IHallRepository halls,
    IAuditScopeFactory audits
) : ICommandHandler<SetPriceListCommand, Result<PerformanceResponse, SetPriceListError>>
{
    public async Task<Result<PerformanceResponse, SetPriceListError>> HandleAsync(
        SetPriceListCommand command,
        CancellationToken cancellationToken)
    {
        var performance = await performances.GetAsync(command.PerformanceId, cancellationToken);
        if (performance is null)
            return new PerformanceErrors.NotFound(command.PerformanceId);

        if (performance.Version != command.ExpectedVersion)
            return new StaleVersionError(command.ExpectedVersion, performance.Version);

        var prices = new List<Price>();
        foreach (var requested in command.Request.Prices)
        {
            var price = Price.Create(requested.Zone, requested.TicketType, requested.PriceInCents);
            if (price.IsFailure)
                return price.Failure;

            prices.Add(price.Value);
        }

        var priceList = PriceList.Create(prices);
        if (priceList.IsFailure)
            return priceList.Failure;

        var hall = await halls.GetAsync(performance.HallId, cancellationToken)
            ?? throw new InvalidOperationException(
                $"Hall {performance.HallId} of performance {command.PerformanceId} does not exist.");
        var set = performance.SetPriceList(priceList.Value, hall);
        if (set.IsFailure)
            return set.Failure;

        using var audit = audits.Begin(
            "audit.performances.price-list-set",
            ("title", performance.Title.Value),
            ("prices", priceList.Value.Prices.Count));

        var saved = await performances.SaveAsync(performance, cancellationToken);
        if (saved.IsFailure)
            return saved.Failure;

        return performance.ToResponse();
    }
}
