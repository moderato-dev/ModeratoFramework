using Catalog.Application.Contracts.Halls;
using Catalog.Application.Contracts.Performances;
using Catalog.Application.Halls;
using Catalog.Application.Performances;
using Catalog.Domain.Shared.Performances;
using Moderato.Messaging;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Abstractions;
using Reservations.Application.Contracts.DiscountCodes;
using Reservations.Application.DiscountCodes;
using Reservations.Domain.Shared.DiscountCodes.Errors;
using ReservationsPerformanceId = Reservations.Domain.Shared.Seatings.PerformanceId;

namespace Ticketing.Host.Seeding;

/// <summary>
/// <c>dotnet Ticketing.Host.dll seed</c>: demo data for a local run, after the Migrator (<c>dotnet run --project
/// src/Ticketing.Migrator</c>). Per configured tenant: hall "Main Hall" (Stalls 3×10, Balcony 2×9, Boxes 2×6: 60
/// seats), "Swan Lake" and "The Nutcracker" priced and put on sale, and the discount codes WELCOME10 (every
/// performance) and PREMIERE25 (Swan Lake). Through the modules' own use cases, in the tenant's scope; the outbox is
/// relayed here so Reservations opens the seatings. A tenant that already has WELCOME10 is left as it is.
/// </summary>
public static partial class DemoData
{
    /// <summary>The command-line verb.</summary>
    public const string Command = "seed";

    private const string WelcomeCode = "WELCOME10";

    private static readonly (string Zone, string[] Rows, int SeatsPerRow, int AdultPriceInCents)[] Zones =
    [
        ("Stalls", ["A", "B", "C"], 10, 4500),
        ("Balcony", ["D", "E"], 9, 3500),
        ("Boxes", ["F", "G"], 6, 6500),
    ];

    /// <summary>Seeds every configured tenant that is not seeded yet.</summary>
    /// <param name="services">The built host's services (nothing needs to run: the relay is called here).</param>
    /// <param name="cancellationToken">Cancels the run.</param>
    /// <returns>A task that completes when every tenant is seeded.</returns>
    public static async Task SeedAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DemoData));
        var time = services.GetRequiredService<TimeProvider>();
        foreach (var tenant in await services.GetRequiredService<ITenantCatalog>().GetAllAsync(cancellationToken))
        {
            await using var scope = services.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(tenant.Id);
            if (await SeedTenantAsync(scope.ServiceProvider, time.GetUtcNow(), cancellationToken))
                LogSeeded(logger, tenant.Id.Value);
            else
                LogAlreadySeeded(logger, tenant.Id.Value);
        }

        var relay = services.GetRequiredService<OutboxRelay>();
        while (await relay.RelayOnceAsync(cancellationToken) > 0)
        {
        }
    }

    private static async Task<bool> SeedTenantAsync(
        IServiceProvider services,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var createCode = services.GetRequiredService<CreateDiscountCodeHandler>();
        var welcome = await createCode.HandleAsync(
            Code(WelcomeCode, 10, 100, now, performanceId: null),
            cancellationToken);
        if (welcome.IsFailure && welcome.Error is DiscountCodeErrors.NotAvailable)
            return false;

        if (welcome.IsFailure)
            throw Failed(WelcomeCode, welcome.Error);

        var hall = await services.GetRequiredService<CreateHallHandler>().HandleAsync(new CreateHallRequest
        {
            Name = "Main Hall",
            Zones = [.. Zones.Select(zone => new ZoneLayout
            {
                Name = zone.Zone,
                Rows = [
                    .. zone.Rows.Select(
                        row => new RowLayout {
                            Label = row,
                            Seats = [.. Enumerable.Range(1, zone.SeatsPerRow).Select(seat => $"{row}{seat}")]
                        })
                ],
            })],
        }, cancellationToken);
        if (hall.IsFailure)
            throw Failed("Main Hall", hall.Error);

        var premiere = await OnSaleAsync(
            services,
            hall.Value.HallId,
            "Swan Lake",
            now.Date.AddDays(14).AddHours(20),
            cancellationToken);
        await OnSaleAsync(
            services,
            hall.Value.HallId,
            "The Nutcracker",
            now.Date.AddDays(21).AddHours(15),
            cancellationToken);
        var premiereCode = await createCode.HandleAsync(
            Code("PREMIERE25", 25, 20, now, new ReservationsPerformanceId(premiere.Value)),
            cancellationToken);
        if (premiereCode.IsFailure)
            throw Failed("PREMIERE25", premiereCode.Error);

        return true;
    }

    private static async Task<PerformanceId> OnSaleAsync(
        IServiceProvider services,
        Catalog.Domain.Shared.Halls.HallId hallId,
        string title,
        DateTime startsAt,
        CancellationToken cancellationToken)
    {
        var starts = new DateTimeOffset(startsAt, TimeSpan.Zero);
        var scheduled = await services.GetRequiredService<SchedulePerformanceHandler>().HandleAsync(
            new SchedulePerformanceRequest {
                HallId = hallId,
                Title = title,
                StartsAt = starts,
                EndsAt = starts.AddHours(2)
            },
            cancellationToken);
        if (scheduled.IsFailure)
            throw Failed(title, scheduled.Error);

        var performanceId = scheduled.Value.PerformanceId;
        var draft = await services.GetRequiredService<GetPerformanceHandler>().HandleAsync(
            performanceId,
            cancellationToken);
        if (draft.IsFailure)
            throw Failed(title, draft.Error);

        var priced = await services.GetRequiredService<SetPriceListHandler>()
            .HandleAsync(performanceId, new SetPriceListRequest
        {
            Prices = [.. Zones.SelectMany(zone => Enum.GetValues<TicketType>().Select(type => new TicketPrice
            {
                Zone = zone.Zone, TicketType = type, PriceInCents = type == TicketType.Adult
                    ? zone.AdultPriceInCents
                    : zone.AdultPriceInCents * 7 / 10,
            }))],
        }, draft.Value.Version, cancellationToken);
        if (priced.IsFailure)
            throw Failed(title, priced.Error);

        var onSale = await services.GetRequiredService<PutPerformanceOnSaleHandler>().HandleAsync(
            performanceId,
            cancellationToken);
        if (onSale.IsFailure)
            throw Failed(title, onSale.Error);

        return performanceId;
    }

    private static CreateDiscountCodeRequest Code(
        string code,
        int percentage,
        int maxRedemptions,
        DateTimeOffset now,
        ReservationsPerformanceId? performanceId) => new()
    {
        Code = code,
        Percentage = percentage,
        MaxRedemptions = maxRedemptions,
        ValidFrom = now.AddDays(-1),
        ValidUntil = now.AddDays(60),
        PerformanceId = performanceId,
    };

    private static InvalidOperationException Failed(string step, object error) =>
        new($"Seeding failed at {step}: {error}");

    [LoggerMessage(Level = LogLevel.Information, Message = "Seeded tenant {TenantId}")]
    private static partial void LogSeeded(ILogger logger, string tenantId);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Tenant {TenantId} already has the demo data: left as it is")]
    private static partial void LogAlreadySeeded(ILogger logger, string tenantId);
}
