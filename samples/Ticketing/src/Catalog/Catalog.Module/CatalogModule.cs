using Catalog.Api.Halls;
using Catalog.Api.Performances;
using Catalog.Application.Contracts;
using Catalog.Application.Contracts.Performances;
using Catalog.Application.Halls;
using Catalog.Application.Performances;
using Catalog.Application.Performances.EventHandlers;
using Catalog.Application.Performances.Jobs;
using Catalog.Domain.Performances.Events;
using Catalog.Domain.Shared;
using Catalog.Infrastructure.Database;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Endpoints;
using Moderato.Auditing;
using Moderato.Auditing.Primitives;
using Moderato.Jobs;
using Moderato.Jobs.Abstractions;
using Moderato.Localization;
using Moderato.Messaging;
using Moderato.Modularity;
using Moderato.StronglyTypedValues;

namespace Catalog.Module;

/// <summary>
/// The Catalog module: halls and performances. Host: <c>builder.AddModule&lt;CatalogModule&gt;()</c>.
/// </summary>
public sealed class CatalogModule : IModule, IModuleWithEndpoints
{
    /// <summary>
    /// The daily run of <see cref="CompletePastPerformancesJob"/>: 04:00 in the organisers' time zone.
    /// </summary>
    private const string CompletePastPerformancesCron = "0 4 * * *";

    /// <summary>The organisers' time zone (IANA).</summary>
    private const string TimeZone = "Europe/Brussels";

    /// <inheritdoc />
    public string Name => CatalogNames.Module;

    /// <inheritdoc />
    public void Install(IServiceCollection services, IConfiguration configuration)
    {
        services.AddStronglyTypedValues(CatalogStronglyTypedValues.Catalog);
        services.AddPermissions(CatalogPermissions.All);
        services.AddModeratoLocalization(
            localization => localization.AddResources(CatalogMessages.Assembly, CatalogMessages.GetParameters));
        services.AddAuditPolicy(Name, AuditLevel.Full, audit => audit
            .Entity("hall", AuditLevel.Full)
            .Entity("performance", AuditLevel.Full));

        services.AddCatalogDatabase(configuration);

        services.AddScoped<CreateHallHandler>();
        services.AddScoped<GetHallHandler>();
        services.AddScoped<ChangeHallLayoutHandler>();
        services.AddScoped<ListHallsHandler>();
        services.AddScoped<SchedulePerformanceHandler>();
        services.AddScoped<GetPerformanceHandler>();
        services.AddScoped<SetPriceListHandler>();
        services.AddScoped<ChangePerformanceHandler>();
        services.AddScoped<PutPerformanceOnSaleHandler>();
        services.AddScoped<CancelPerformanceHandler>();
        services.AddScoped<FindPerformancesHandler>();
        services.AddScoped<ICatalogPerformances, CatalogPerformances>();   // the synchronous contract for other modules

        services.AddMessaging(Name, messaging => messaging
            .Publishes<PerformancePutOnSaleIntegrationEvent>()
            .Publishes<PerformanceCancelledIntegrationEvent>()
            .Publishes<PerformanceCompletedIntegrationEvent>()
            .Handles<PerformancePutOnSale, PublishPerformancePutOnSale>()
            .Handles<PerformanceCancelled, PublishPerformanceCancelled>()
            .Handles<PerformanceCompleted, PublishPerformanceCompleted>()
            .UseCatalogDatabase());

        services.AddJobs(Name, jobs => jobs
            .AddJob<CompletePastPerformancesJob>()
            .AddRecurring(CompletePastPerformancesJob.Name, new CompletePastPerformancesArgs(),
                JobSchedule.Cron(CompletePastPerformancesCron), TimeZone, RecurringScope.PerTenant));
    }

    /// <inheritdoc />
    public void MapEndpoints(IEndpointRouteBuilder app) => app
        .Map<CreateHallEndpoint>()
        .Map<GetHallEndpoint>()
        .Map<ChangeHallLayoutEndpoint>()
        .Map<ListHallsEndpoint>()
        .Map<SchedulePerformanceEndpoint>()
        .Map<GetPerformanceEndpoint>()
        .Map<SetPriceListEndpoint>()
        .Map<ChangePerformanceEndpoint>()
        .Map<PutPerformanceOnSaleEndpoint>()
        .Map<CancelPerformanceEndpoint>()
        .Map<FindPerformancesEndpoint>();
}
