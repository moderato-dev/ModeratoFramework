using Catalog.Application.Contracts.Halls.Requests;
using Catalog.Application.Contracts.Halls;
using Catalog.Application.Contracts.Performances.Requests;
using Catalog.Application.Contracts.Performances;
using Catalog.Application.Halls;
using Catalog.Application.Performances;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Venues;
using Moderato.Messaging;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Tenants.Contracts;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;
using Reservations.Application.Contracts.DiscountCodes.Requests;
using Reservations.Application.DiscountCodes;
using Reservations.Domain.Shared.DiscountCodes.Errors;
using Ticketing.Host.SigningUp;
using ReservationsPerformanceId = Reservations.Domain.Shared.Seatings.PerformanceId;

namespace Ticketing.Host.Seeding;

public static partial class DemoData
{
    public const string Command = "seed";

    private const string WelcomeCode = "WELCOME10";

    private static readonly (string Zone, string[] Rows, int SeatsPerRow, int AdultPriceInCents)[] Zones =
    [
        ("Stalls", ["A", "B", "C"], 10, 4500),
        ("Balcony", ["D", "E"], 9, 3500),
        ("Boxes", ["F", "G"], 6, 6500),
    ];

    // The venues of every organisation: the unit type (ADR-0065).
    private static readonly (string Slug, string Name)[] Venues =
    [
        ("city-theatre", "City Theatre"),
        ("riverside-hall", "Riverside Hall"),
    ];

    // The admins are personas of personas.json.
    private static readonly (Guid Id, string Slug, string Name, string AdminEmail)[] Tenants =
    [
        (Guid.Parse("0193f000-0000-7000-8000-000000000001"), "acme-events", "Acme Events", "alice@acme.example"),
        (Guid.Parse("0193f000-0000-7000-8000-000000000002"), "globex-live", "Globex Live", "grace@globex.example"),
    ];

    public static async Task CreateTenantsAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);
        await using var scope = services.CreateAsyncScope();
        foreach (var (id, slug, name, adminEmail) in Tenants)
        {
            var created = await scope.ServiceProvider.GetRequiredService<ITenantCreator>().CreateAsync<SignUpError>(
                new NewTenant(TenantSlug.From(slug), name) { Id = TenantId.From(id) },
                error => error,
                async (tenantServices, token) =>
                    (await tenantServices.GetRequiredService<ITenantAdmins>().NameFirstAsync(adminEmail, token))
                        .MapError(error => (SignUpError)error),
                cancellationToken);
            if (created.IsFailure && created.Error is not TenantExistsError)
                throw Failed(slug, created.Error);
        }
    }

    public static async Task SeedAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DemoData));
        var time = services.GetRequiredService<TimeProvider>();
        await CreateTenantsAsync(services, cancellationToken);
        await PlatformAdmin.CreateAsync(services, cancellationToken);
        foreach (var tenant in await services.GetRequiredService<ITenantCatalog>().GetAllAsync(cancellationToken))
        {
            await using var scope = services.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(tenant);
            if (await SeedTenantAsync(scope.ServiceProvider, time.GetUtcNow(), cancellationToken))
                LogSeeded(logger, tenant.Slug.Value, tenant.Id.Value);
            else
                LogAlreadySeeded(logger, tenant.Slug.Value, tenant.Id.Value);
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
        await SeedVenuesAsync(services, cancellationToken);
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

    private static async Task SeedVenuesAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var venues = services.GetRequiredService<IUnitRepository<Venue>>();
        var time = services.GetRequiredService<TimeProvider>();
        foreach (var (slug, name) in Venues)
        {
            var unitSlug = UnitSlug.From(slug);
            if (await venues.SlugExistsAsync(unitSlug, cancellationToken))
                continue;

            var venue = Venue.Create(unitSlug, name, time);
            if (venue.IsFailure)
                throw Failed(slug, venue.Error);

            var added = await venues.AddAsync(venue.Value, cancellationToken);
            if (added.IsFailure)
                throw Failed(slug, added.Error);
        }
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
            new GetPerformanceQuery(performanceId),
            cancellationToken);
        if (draft.IsFailure)
            throw Failed(title, draft.Error);

        var prices = new SetPriceListRequest
        {
            Prices = [.. Zones.SelectMany(zone => Enum.GetValues<TicketType>().Select(type => new TicketPrice
            {
                Zone = zone.Zone, TicketType = type, PriceInCents = type == TicketType.Adult
                    ? zone.AdultPriceInCents
                    : zone.AdultPriceInCents * 7 / 10,
            }))],
        };
        var priced = await services.GetRequiredService<SetPriceListHandler>().HandleAsync(
            new SetPriceListCommand(performanceId, prices, draft.Value.Version),
            cancellationToken);
        if (priced.IsFailure)
            throw Failed(title, priced.Error);

        var onSale = await services.GetRequiredService<PutPerformanceOnSaleHandler>().HandleAsync(
            new PutPerformanceOnSaleCommand(performanceId),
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

    [LoggerMessage(Level = LogLevel.Information, Message = "Seeded tenant {TenantSlug} ({TenantId})")]
    private static partial void LogSeeded(ILogger logger, string tenantSlug, Guid tenantId);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Tenant {TenantSlug} ({TenantId}) already has the demo data: left as it is")]
    private static partial void LogAlreadySeeded(ILogger logger, string tenantSlug, Guid tenantId);
}
