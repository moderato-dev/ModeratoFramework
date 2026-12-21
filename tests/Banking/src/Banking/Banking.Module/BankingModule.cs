using Banking.Api;
using Banking.Api.Accounts;
using Banking.Api.Customers;
using Banking.Application.Accounts;
using Banking.Application.Accounts.EventHandlers;
using Banking.Application.Accounts.Jobs;
using Banking.Application.Contracts;
using Banking.Application.Contracts.Accounts;
using Banking.Application.Customers;
using Banking.Application.Customers.EventHandlers;
using Banking.Domain.Accounts.Events;
using Banking.Domain.Shared;
using Banking.Infrastructure.Database;
using Banking.Infrastructure.Database.Accounts;
using Banking.Infrastructure.Database.Maintenance;
using Banking.Infrastructure.Sanctions;
using Microsoft.AspNetCore.Authorization;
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

namespace Banking.Module;

// <snippet:banking-module>
// explicit; host: builder.AddModule<BankingModule>().
/// <summary>
/// The Banking module: customers and their accounts. Host: <c>builder.AddModule&lt;BankingModule&gt;()</c>.
/// </summary>
public sealed class BankingModule : IModule, IModuleWithEndpoints
{
    /// <inheritdoc />
    public string Name => BankingNames.Module;

    /// <inheritdoc />
    public void Install(IServiceCollection services, IConfiguration configuration)
    {
        // generated ID catalog: route values, JSON, EF Core, messages
        services.AddStronglyTypedValues(BankingStronglyTypedValues.Catalog);
        services.AddPermissions(BankingPermissions.All);
        services.AddBankingPolicies();
        // resource rules: handlers call CanAsync
        services.AddScoped<IAuthorizationHandler, AccountAuthorizationHandler>();
        services.AddModeratoLocalization(
            localization => localization.AddResources(BankingMessages.Assembly, BankingMessages.GetParameters));
        services.AddAuditPolicy(Name, AuditLevel.Full, audit => audit
            // personal data out of the audit
            .Entity(
                "customer",
                AuditLevel.Full,
                customer => customer.ExcludeValue("name").ExcludeValue("onlineBankingUserId")));

        services.AddBankingDatabase(configuration);
        services.AddSanctionsScreening(); // outbound integration adapter
        AddHandlers(services);

        // <snippet:module-messaging>
        services.AddMessaging(Name, messaging => messaging
            // <snippet-hide:banking-module> messaging.md
            .Publishes<AccountOpenedIntegrationEvent>()
            .Publishes<DailyBalanceSummaryIntegrationEvent>()
            .Publishes<WelcomeBonusDueIntegrationEvent>()
            .Handles<AccountOpened, PublishAccountOpened>()
            .On<AccountOpenedIntegrationEvent>().HandleWith<RecordAccountOpened>()
            // <snippet:schedule-welcome-bonus>
            // a timeout: no subscriber class; args, due time, correlation; on a dedicated Due event because
            // AccountOpened already has its subscriber
            .On<WelcomeBonusDueIntegrationEvent>().ScheduleTimeout<PayWelcomeBonusJob, PayWelcomeBonusArgs>(
                e => new(e.AccountId), e => e.DueAt, e => e.AccountId)
            // </snippet:schedule-welcome-bonus>
            // </snippet-hide:banking-module>
            // module extension: UseEntityFrameworkOutbox<TDbContext>() + UseEntityFrameworkAuditing<TDbContext>(…)
            .UseBankingDatabase());
        // </snippet:module-messaging>

        // <snippet-hide:banking-module> services.AddJobs(Name, jobs => jobs…): jobs.md
        // <snippet:module-jobs>
        services.AddJobs(Name, jobs => jobs
            .AddJob<PayWelcomeBonusJob>()
            .AddJob<PublishDailyBalanceSummaryJob>()
            .AddRecurring(PublishDailyBalanceSummaryJob.Name, new PublishDailyBalanceSummaryArgs(),
                JobSchedule.Cron("0 6 * * *"), PublishDailyBalanceSummaryJob.TimeZone, RecurringScope.PerTenant)
            .AddJob<PurgeExpiredRecordsJob>()
            .AddRecurring(PurgeExpiredRecordsJob.Name, new PurgeExpiredRecordsArgs(),
                JobSchedule.Every(TimeSpan.FromHours(1)), PublishDailyBalanceSummaryJob.TimeZone, RecurringScope.Host));
        // </snippet:module-jobs>
        // </snippet-hide:banking-module>
    }

    /// <inheritdoc />
    public void MapEndpoints(IEndpointRouteBuilder app) => app
        .Map<RegisterCustomerEndpoint>()
        // <snippet-hide> one per use case
        .Map<GetCustomerEndpoint>()
        .Map<BlockCustomerEndpoint>()
        .Map<EligibleCustomersEndpoint>()
        .Map<OpenAccountEndpoint>()
        .Map<CustomerAccountsEndpoint>()
        .Map<GetAccountEndpoint>()
        .Map<RenameAccountEndpoint>()
        .Map<ChangeAccountSettingsEndpoint>()
        .Map<DepositEndpoint>()
        .Map<WithdrawEndpoint>()
        // </snippet-hide>
        .Map<CloseAccountEndpoint>();

    private static void AddHandlers(IServiceCollection services) => services
        .AddScoped<RegisterCustomerHandler>()
        // <snippet-hide> one per use case
        .AddScoped<GetCustomerHandler>()
        .AddScoped<BlockCustomerHandler>()
        .AddScoped<EligibleCustomersLookupHandler>()
        .AddScoped<OpenAccountHandler>()
        .AddScoped<GetAccountHandler>()
        .AddScoped<CustomerAccountsHandler>()
        .AddScoped<RenameAccountHandler>()
        .AddScoped<ChangeAccountSettingsHandler>()
        .AddScoped<DepositHandler>()
        .AddScoped<WithdrawHandler>()
        // </snippet-hide>
        .AddScoped<CloseAccountHandler>();
}
// </snippet:banking-module>
