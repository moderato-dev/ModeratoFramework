using Catalog.Api.Halls;
using Catalog.Api.Performances;
using Catalog.Api.Venues;
using Catalog.Application.Contracts.Performances.Events;
using Catalog.Application.Contracts;
using Catalog.Application.Contracts.Performances.Queries;
using Catalog.Application.Contracts.Performances.Responses;
using Catalog.Application.Halls;
using Catalog.Application.Performances;
using Catalog.Application.Performances.EventHandlers;
using Catalog.Application.Performances.Jobs;
using Catalog.Application.Venues;
using Catalog.Domain.Performances.Events;
using Catalog.Domain.Shared;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Catalog.Infrastructure.Database;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Mcp;
using Moderato.Auditing;
using Moderato.Auditing.Primitives;
using Moderato.Contracts;
using Moderato.Jobs;
using Moderato.Jobs.Abstractions;
using Moderato.Localization;
using Moderato.Messaging;
using Moderato.Modularity;
using Moderato.Results;
using Moderato.StronglyTypedValues;

namespace Catalog.Module;

public sealed class CatalogModule : IModule, IModuleWithEndpoints, IModuleWithMcp
{
    private const string CompletePastPerformancesCron = "0 4 * * *";
    private const string TimeZone = "Europe/Brussels";
    public string Name => CatalogNames.Module;

    public void Install(IServiceCollection services, IConfiguration configuration)
    {
        services.AddStronglyTypedValues(CatalogStronglyTypedValues.Catalog);
        services.AddPermissions(CatalogPermissions.All);
        services.AddModeratoLocalization(
            localization => localization.AddResources(CatalogMessages.Assembly, CatalogMessages.GetParameters));
        services.AddAuditPolicy(Name, AuditLevel.Full, audit => audit
            .Entity("hall", AuditLevel.Full, hall => hall.Ignore("seats"))   // thousands per hall
            .Entity("performance", AuditLevel.Full)
            .Entity("venue", AuditLevel.Full));

        services.AddCatalogDatabase(configuration);

        services.AddScoped<CreateHallHandler>();
        services.AddScoped<CreateVenueHandler>();
        services.AddScoped<RenameVenueHandler>();
        services.AddScoped<GetHallHandler>();
        services.AddScoped<ChangeHallLayoutHandler>();
        services.AddScoped<ListHallsHandler>();
        services.AddScoped<SchedulePerformanceHandler>();
        services.AddScoped<GetPerformanceHandler>();
        services.AddScoped<SetPriceListHandler>();
        services.AddScoped<GetPerformancePatchHandler>();
        services.AddScoped<ChangePerformanceHandler>();
        services.AddScoped<PutPerformanceOnSaleHandler>();
        services.AddScoped<CancelPerformanceHandler>();
        services.AddScoped<FindPerformancesHandler>();
        // for other modules
        services.AddScoped<
            IQueryHandler<GetPriceListQuery, Result<PerformancePriceList, PerformanceErrors.NotFound>>,
            GetPriceListHandler>();
        services.AddScoped<
            IQueryHandler<GetTitlesQuery, IReadOnlyDictionary<PerformanceId, string>>,
            GetTitlesHandler>();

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

    public void MapEndpoints(IEndpointRouteBuilder app) => app
        .Map<CreateVenueEndpoint>()
        .Map<RenameVenueEndpoint>()
        .Map<GetVenueAccessEndpoint>()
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

    public void AddMcp(McpModuleBuilder mcp) => mcp.AddTools<PerformanceTools>();
}
