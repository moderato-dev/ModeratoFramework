using Banking.Api;
using Banking.Api.Accounts;
using Banking.Api.Branches;
using Banking.Api.Customers;
using Banking.Api.Transfers;
using Banking.Application.Accounts;
using Banking.Application.Accounts.EventHandlers;
using Banking.Application.Accounts.Jobs;
using Banking.Application.Branches;
using Banking.Application.Contracts.Accounts.Events;
using Banking.Application.Contracts;
using Banking.Application.Contracts.Customers.Queries;
using Banking.Application.Contracts.Customers.Responses;
using Banking.Application.Contracts.Transfers.Events;
using Banking.Application.Customers;
using Banking.Application.SafeDepositBoxes;
using Banking.Application.Customers.EventHandlers;
using Banking.Application.Transfers;
using Banking.Application.Transfers.EventHandlers;
using Banking.Application.Transfers.Jobs;
using Banking.Domain.Accounts.Events;
using Banking.Domain.Shared.Customers.Errors;
using Banking.Domain.Shared;
using Banking.Domain.Transfers.Events;
using Banking.Infrastructure.Database;
using Banking.Infrastructure.Database.Accounts;
using Banking.Infrastructure.Sanctions;
using Microsoft.AspNetCore.Authorization;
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
using Moderato.Settings;
using Moderato.Settings.Abstractions;
using Moderato.StronglyTypedValues;

namespace Banking.Module;

// <snippet:banking-module>
// explicit; host: builder.AddModule<BankingModule>().
public sealed class BankingModule : IModule, IModuleWithEndpoints, IModuleWithMcp
{
    public string Name => BankingNames.Module;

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

        // <snippet-hide:banking-module> services.AddSettings<T>(section, …): settings.md
        // <snippet:setting-registration>
        services.AddSettings<AccountLimitSettings>(AccountLimitSettings.Section, settings => settings
            .Setting(s => s.MaxAccountsPerCustomer, SettingLayer.Platform, SettingLayer.Tenant)
            .Limit(
                s => s.MaxAccountsPerCustomer,
                SettingLimit.Range(1, AccountLimitSettings.HighestMaxAccountsPerCustomer))
            .ChangedWith(SettingLayer.Platform, BankingPermissions.SettingsManagePlatform)
            .ChangedWith(SettingLayer.Tenant, BankingPermissions.SettingsManageTenant));
        // </snippet:setting-registration>
        // <snippet:secret-setting-registration>
        services.AddSettings<SanctionsSettings>(SanctionsSettings.Section, settings => settings
            .Setting(s => s.ApiKey, SettingLayer.Tenant)
            .ChangedWith(SettingLayer.Tenant, BankingPermissions.SettingsManageTenant));
        // </snippet:secret-setting-registration>
        // </snippet-hide:banking-module>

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
            // <snippet-hide:module-messaging> a process manager: long-running-processes.md
            // <snippet:transfer-messaging>
            .Publishes<TransferStartedIntegrationEvent>()
            .Publishes<TransferEntryRequestedIntegrationEvent>()
            .Publishes<TransferEntryAnsweredIntegrationEvent>()
            .Handles<TransferStarted, PublishTransferStarted>()
            .Handles<TransferEntryRequested, PublishTransferEntryRequested>()
            .Handles<TransferEntryAnswered, PublishTransferEntryAnswered>()
            // the account books or refuses, and always answers
            .On<TransferEntryRequestedIntegrationEvent>().HandleWith<BookTransferEntry>()
            // the transfer takes its next step
            .On<TransferEntryAnsweredIntegrationEvent>().HandleWith<RecordTransferEntry>()
            // the deadline
            .On<TransferStartedIntegrationEvent>().ScheduleTimeout<ExpireTransferJob, ExpireTransferArgs>(
                e => new(e.TransferId), e => e.DueAt, e => e.TransferId)
            // </snippet:transfer-messaging>
            // </snippet-hide:module-messaging>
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
            .AddJob<ExpireTransferJob>()
            .AddJob<PublishDailyBalanceSummaryJob>()
            .AddRecurring(PublishDailyBalanceSummaryJob.Name, new PublishDailyBalanceSummaryArgs(),
                JobSchedule.Cron("0 6 * * *"), PublishDailyBalanceSummaryJob.TimeZone, RecurringScope.PerTenant));
        // </snippet:module-jobs>
        // </snippet-hide:banking-module>
    }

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
        .Map<GetAccountLimitsEndpoint>()
        .Map<ChangeAccountLimitsEndpoint>()
        .Map<ChangePlatformAccountLimitsEndpoint>()
        .Map<SetSanctionsApiKeyEndpoint>()
        .Map<DepositEndpoint>()
        .Map<WithdrawEndpoint>()
        .Map<StartTransferEndpoint>()
        .Map<GetTransferEndpoint>()
        .Map<CreateBranchEndpoint>()
        .Map<RenameBranchEndpoint>()
        .Map<ArchiveBranchEndpoint>()
        .Map<RestoreBranchEndpoint>()
        // </snippet-hide>
        .Map<CloseAccountEndpoint>();

    // <snippet-hide:banking-module> only in an app with MCP: Moderato.AspNetCore.Mcp.md
    // <snippet:module-tools>
    public void AddMcp(McpModuleBuilder mcp) => mcp.AddTools<AccountTools>();
    // </snippet:module-tools>
    // </snippet-hide:banking-module>

    private static void AddHandlers(IServiceCollection services) => services
        .AddScoped<RegisterCustomerHandler>()
        // <snippet-hide> one per use case
        .AddScoped<GetCustomerHandler>()
        // <snippet:query-for-other-modules>
        .AddScoped<
            IQueryHandler<GetCustomerQuery, Result<CustomerResponse, CustomerErrors.NotFound>>,
            GetCustomerHandler>()
        // </snippet:query-for-other-modules>
        .AddScoped<BlockCustomerHandler>()
        .AddScoped<EligibleCustomersLookupHandler>()
        .AddScoped<OpenAccountHandler>()
        .AddScoped<GetAccountHandler>()
        .AddScoped<CustomerAccountsHandler>()
        .AddScoped<RenameAccountHandler>()
        .AddScoped<GetAccountPatchHandler>()
        .AddScoped<ChangeAccountSettingsHandler>()
        .AddScoped<ChangeAccountLimitsHandler>()
        .AddScoped<GetAccountLimitsHandler>()
        .AddScoped<SetSanctionsApiKeyHandler>()
        .AddScoped<DepositHandler>()
        .AddScoped<WithdrawHandler>()
        .AddScoped<StartTransferHandler>()
        .AddScoped<GetTransferHandler>()
        .AddScoped<BoxesInRegionHandler>()
        .AddScoped<CreateBranchHandler>()
        .AddScoped<RenameBranchHandler>()
        .AddScoped<ArchiveBranchHandler>()
        .AddScoped<RestoreBranchHandler>()
        // </snippet-hide>
        .AddScoped<CloseAccountHandler>();
}
// </snippet:banking-module>
