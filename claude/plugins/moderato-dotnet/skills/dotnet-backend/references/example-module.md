# Example: module wiring

Source: `tests/Banking/src/Banking/Banking.Module`. Everything the module needs is installed here, explicitly, no scanning (ADR-0001). Repository, DbContext, registration: [example-infrastructure.md](example-infrastructure.md).

<!-- snippet: banking-module -->
```csharp
// Banking.Module/BankingModule.cs — explicit; host: builder.AddModule<BankingModule>().
public sealed class BankingModule : IModule, IModuleWithEndpoints
{
    public string Name => BankingNames.Module;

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

        services.AddMessaging(Name, messaging => messaging
            // … messaging.md
            .UseBankingDatabase()); // module extension: UseEntityFrameworkOutbox<TDbContext>() + UseEntityFrameworkAuditing<TDbContext>(…)

        // … services.AddJobs(Name, jobs => jobs…): jobs.md
    }

    public void MapEndpoints(IEndpointRouteBuilder app) => app
        .Map<RegisterCustomerEndpoint>()
        // … one per use case
        .Map<CloseAccountEndpoint>();

    private static void AddHandlers(IServiceCollection services) => services
        .AddScoped<RegisterCustomerHandler>()
        // … one per use case
        .AddScoped<CloseAccountHandler>();
}
```
