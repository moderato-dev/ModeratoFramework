using Catalog.Api.Halls.ChangeHallLayout;
using Catalog.Api.Halls.CreateHall;
using Catalog.Api.Halls.GetHall;
using Catalog.Api.Halls.ListHalls;
using Catalog.Api.Performances.CancelPerformance;
using Catalog.Api.Performances.ChangePerformance;
using Catalog.Api.Performances.FindPerformances;
using Catalog.Api.Performances.GetPerformance;
using Catalog.Api.Performances.PutPerformanceOnSale;
using Catalog.Api.Performances.SchedulePerformance;
using Catalog.Api.Performances.SetPriceList;
using Catalog.Application.Contracts;
using Catalog.Application.Contracts.Performances;
using Catalog.Application.Halls.ChangeHallLayout;
using Catalog.Application.Halls.CreateHall;
using Catalog.Application.Halls.GetHall;
using Catalog.Application.Halls.ListHalls;
using Catalog.Application.Performances.CancelPerformance;
using Catalog.Application.Performances.ChangePerformance;
using Catalog.Application.Performances.CompletePastPerformances;
using Catalog.Application.Performances.FindPerformances;
using Catalog.Application.Performances.GetPerformance;
using Catalog.Application.Performances.GetPriceList;
using Catalog.Application.Performances.PutPerformanceOnSale;
using Catalog.Application.Performances.SchedulePerformance;
using Catalog.Application.Performances.SetPriceList;
using Catalog.Domain.Performances;
using Catalog.Domain.Shared;
using Catalog.Infrastructure.Database;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Endpoints;
using Moderato.Auditing;
using Moderato.Auditing.Abstractions;
using Moderato.Ids;
using Moderato.Jobs;
using Moderato.Jobs.Abstractions;
using Moderato.Localization;
using Moderato.Messaging;
using Moderato.Modularity;

namespace Catalog.Module;

/// <summary>The Catalog module: halls and performances. Host: <c>builder.AddModule&lt;CatalogModule&gt;()</c>.</summary>
public sealed class CatalogModule : IModule, IModuleWithEndpoints
{
    /// <summary>The daily run of <see cref="CompletePastPerformancesJob"/>: 04:00 in the organisers' time zone.</summary>
    private const string CompletePastPerformancesCron = "0 4 * * *";

    /// <summary>The organisers' time zone (IANA).</summary>
    private const string TimeZone = "Europe/Brussels";

    /// <inheritdoc />
    public string Name => CatalogNames.Module;

    /// <inheritdoc />
    public void Install(IServiceCollection services, IConfiguration configuration)
    {
        services.AddStronglyTypedIds(CatalogStronglyTypedIds.Catalog);
        services.AddPermissions(CatalogPermissions.All);
        services.AddModeratoLocalization(localization => localization.AddResources(CatalogMessages.Assembly, CatalogMessages.GetParameters));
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
            .Publishes<PerformancePutOnSaleIntegrationEvent>(CatalogMessageTypes.PerformancePutOnSale)
            .Publishes<PerformanceCancelledIntegrationEvent>(CatalogMessageTypes.PerformanceCancelled)
            .Publishes<PerformanceCompletedIntegrationEvent>(CatalogMessageTypes.PerformanceCompleted)
            .Handles<PerformancePutOnSale, PublishPerformancePutOnSale>()
            .Handles<PerformanceCancelled, PublishPerformanceCancelled>()
            .Handles<PerformanceCompleted, PublishPerformanceCompleted>()
            .UseCatalogDatabase());

        services.AddJobs(Name, jobs => jobs
            .AddJob<CompletePastPerformancesJob, CompletePastPerformancesArgs>(CompletePastPerformancesJob.Name)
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
