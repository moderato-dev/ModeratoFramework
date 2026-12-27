using System.Text.Json;
using Banking.Application.Accounts;
using Banking.Application.Contracts;
using Banking.Domain.Accounts;
using Banking.Domain.Shared;
using Banking.Infrastructure.Database;
using Banking.Infrastructure.Sanctions;
using Moderato.Testing.Architecture;

namespace Banking.ConventionTests;

// <snippet:module-conventions>
public sealed class FollowingTheModuleConventions
{
    private static readonly ModuleConventions Banking = ModuleConventions.For(module => module
        .DomainShared(typeof(BankingNames).Assembly)
        .Domain(typeof(Account).Assembly)
        .ApplicationContracts(typeof(BankingPermissions).Assembly)
        .Application(typeof(DepositHandler).Assembly)
        .Infrastructure(typeof(BankingDbContext).Assembly, typeof(SanctionsScreeningClient).Assembly)
        .Api(typeof(Banking.Api.BankingPolicies).Assembly)
        .Module(typeof(Banking.Module.BankingModule).Assembly)
        .Migrations(typeof(Banking.Database.Migrations.BankingMigrations).Assembly));

    [Fact]
    public void The_domain_sees_only_the_BCL_and_the_framework_kernel() => Banking.DomainIsPure();

    [Fact]
    public void Other_modules_are_reached_only_through_their_contracts() => Banking.ModulesReferenceOnlyContracts();

    [Fact]
    public void Every_handler_takes_a_CancellationToken() => Banking.HandlersTakeCancellationToken();

    [Fact]
    public void Every_use_case_saves_through_one_repository() => Banking.HandlersWriteThroughOneRepository();

    [Fact]
    public void Endpoints_leave_resource_checks_to_the_handlers() => Banking.EndpointsLeaveResourceChecksToHandlers();

    [Fact]
    public void No_repository_port_or_contract_exposes_IQueryable() => Banking.RepositoriesDoNotExposeIQueryable();

    [Fact]
    public void EF_Core_maps_the_aggregates_without_row_classes() => Banking.AggregatesAreMappedDirectly();

    // <snippet-hide> the same for the isolation filters, migrations marker, folders, booleans and enums (table below)
    [Fact]
    public void A_use_case_that_is_only_in_the_app_has_no_tool_and_takes_no_access_token() =>
        Banking.OnlyInAppUseCasesStayInTheApp();

    [Fact]
    public void A_tool_for_AI_clients_has_a_permission_one_use_case_and_a_page_for_a_list() =>
        Banking.ToolsAreThinAdapters();

    [Fact]
    public void No_query_goes_past_the_tenant_and_unit_filter() => Banking.QueriesKeepTheIsolationFilters();

    [Fact]
    public void The_migrations_assembly_is_marked_for_the_Migrator() => Banking.MigrationsAssemblyIsMarked();

    [Fact]
    public void The_migrations_are_numbered_in_their_names() => Banking.MigrationsAreNumbered();

    [Fact]
    public void Folders_follow_the_aggregate_with_its_subfolders() => Banking.FoldersFollowTheAggregate();

    [Fact]
    public void Booleans_read_as_questions() => Banking.BooleansUseVerbPrefix();

    [Fact]
    public void Enums_are_strings_on_the_wire() => Banking.EnumsAreStringsOnTheWire();
    // </snippet-hide>

    [Fact]
    public void Permissions_are_module_area_action() => Banking.PermissionNamesFollowTheFormat(BankingNames.Module);

    [Fact]
    public void Every_domain_error_is_translated_in_English_and_Dutch() =>
        Banking.DomainErrorsAreTranslated(new Dictionary<string, IEnumerable<string>>
        {
            ["en"] = TextsOf("en").Keys,
            ["nl"] = TextsOf("nl").Keys,
        });

    // <snippet-hide> AuditKeysAreTranslated the same way; TextsOf(locale): the texts by key of locales/<locale>.json
    [Fact]
    public void Every_audit_key_has_a_text_with_only_values_it_carries() =>
        Banking.AuditKeysAreTranslated(new Dictionary<string, Dictionary<string, string>>
        {
            ["en"] = TextsOf("en"),
            ["nl"] = TextsOf("nl"),
        });

    private static Dictionary<string, string> TextsOf(string locale)
    {
        using var stream = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "locales", $"{locale}.json"));
        using var document = JsonDocument.Parse(stream);
        return document.RootElement.EnumerateObject()
            .Where(property => property.Value.ValueKind == JsonValueKind.String)
            .ToDictionary(property => property.Name, property => property.Value.GetString()!);
    }
    // </snippet-hide>
}
// </snippet:module-conventions>
