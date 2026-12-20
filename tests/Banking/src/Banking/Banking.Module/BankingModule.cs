using Banking.Api;
using Banking.Api.Accounts.ChangeAccountSettings;
using Banking.Api.Accounts.CloseAccount;
using Banking.Api.Accounts.CustomerAccounts;
using Banking.Api.Accounts.Deposit;
using Banking.Api.Accounts.GetAccount;
using Banking.Api.Accounts.OpenAccount;
using Banking.Api.Accounts.RenameAccount;
using Banking.Api.Accounts.Withdraw;
using Banking.Api.Customers.BlockCustomer;
using Banking.Api.Customers.EligibleCustomers;
using Banking.Api.Customers.GetCustomer;
using Banking.Api.Customers.RegisterCustomer;
using Banking.Application.Accounts;
using Banking.Application.Accounts.ChangeAccountSettings;
using Banking.Application.Accounts.CloseAccount;
using Banking.Application.Accounts.CustomerAccounts;
using Banking.Application.Accounts.Deposit;
using Banking.Application.Accounts.GetAccount;
using Banking.Application.Accounts.OpenAccount;
using Banking.Application.Accounts.PayWelcomeBonus;
using Banking.Application.Accounts.RenameAccount;
using Banking.Application.Accounts.Withdraw;
using Banking.Application.Contracts;
using Banking.Application.Contracts.Accounts;
using Banking.Application.Customers.BlockCustomer;
using Banking.Application.Customers.EligibleCustomers;
using Banking.Application.Customers.GetCustomer;
using Banking.Application.Customers.PrimaryAccount;
using Banking.Application.Customers.RegisterCustomer;
using Banking.Domain.Accounts;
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
using Moderato.StronglyTypedValues;
using Moderato.Jobs;
using Moderato.Jobs.Abstractions;
using Moderato.Localization;
using Moderato.Messaging;
using Moderato.Modularity;

namespace Banking.Module;

// <snippet:banking-module>
// explicit; host: builder.AddModule<BankingModule>().
/// <summary>The Banking module: customers and their accounts. Host: <c>builder.AddModule&lt;BankingModule&gt;()</c>.</summary>
public sealed class BankingModule : IModule, IModuleWithEndpoints
{
    /// <inheritdoc />
    public string Name => BankingNames.Module;

    /// <inheritdoc />
    public void Install(IServiceCollection services, IConfiguration configuration)
    {
        services.AddStronglyTypedValues(BankingStronglyTypedValues.Catalog);   // generated ID catalog: route values, JSON, EF Core, messages
        services.AddPermissions(BankingPermissions.All);
        services.AddBankingPolicies();
        services.AddScoped<IAuthorizationHandler, AccountAuthorizationHandler>();   // resource rules: handlers call CanAsync
        services.AddModeratoLocalization(localization => localization.AddResources(BankingMessages.Assembly, BankingMessages.GetParameters));
        services.AddAuditPolicy(Name, AuditLevel.Full, audit => audit
            .Entity("customer", AuditLevel.Full, customer => customer.ExcludeValue("name").ExcludeValue("onlineBankingUserId"))); // personal data out of the audit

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
            // a timeout: no subscriber class; args, due time, correlation; on a dedicated Due event because AccountOpened already has its subscriber
            .On<WelcomeBonusDueIntegrationEvent>().ScheduleTimeout<PayWelcomeBonusJob, PayWelcomeBonusArgs>(
                e => new(e.AccountId), e => e.DueAt, e => e.AccountId)
            // </snippet:schedule-welcome-bonus>
            // </snippet-hide:banking-module>
            .UseBankingDatabase()); // module extension: UseEntityFrameworkOutbox<TDbContext>() + UseEntityFrameworkAuditing<TDbContext>(…)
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
