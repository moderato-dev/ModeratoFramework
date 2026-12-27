using System.Reflection;
using System.Text.Json;
using Moderato.Testing.Architecture;

namespace Ticketing.ConventionTests;

public sealed class FollowingThePaymentsConventions
{
    private static readonly ModuleConventions Conventions = ModuleConventions.For(module => module
        .DomainShared(Assembly.Load("Payments.Domain.Shared"))
        .Domain(Assembly.Load("Payments.Domain"))
        .ApplicationContracts(Assembly.Load("Payments.Application.Contracts"))
        .Application(Assembly.Load("Payments.Application"))
        .Infrastructure(
            Assembly.Load("Payments.Infrastructure.Database"),
            Assembly.Load("Payments.Infrastructure.FakePsp"))
        .Api(Assembly.Load("Payments.Api"))
        .Module(Assembly.Load("Payments.Module"))
        .Migrations(Assembly.Load("Payments.Database.Migrations")));

    [Fact]
    public void The_domain_sees_only_the_BCL_and_the_framework_kernel() => Conventions.DomainIsPure();

    [Fact]
    public void Other_modules_are_reached_only_through_their_contracts() => Conventions.ModulesReferenceOnlyContracts();

    [Fact]
    public void Every_handler_takes_a_CancellationToken() => Conventions.HandlersTakeCancellationToken();

    [Fact]
    public void Every_use_case_saves_through_one_repository() => Conventions.HandlersWriteThroughOneRepository();

    [Fact]
    public void Endpoints_leave_resource_checks_to_the_handlers() =>
        Conventions.EndpointsLeaveResourceChecksToHandlers();

    [Fact]
    public void A_use_case_that_is_only_in_the_app_has_no_tool_and_takes_no_access_token() =>
        Conventions.OnlyInAppUseCasesStayInTheApp();

    [Fact]
    public void A_tool_for_AI_clients_has_a_permission_one_use_case_and_a_page_for_a_list() =>
        Conventions.ToolsAreThinAdapters();

    [Fact]
    public void No_repository_port_or_contract_exposes_IQueryable() => Conventions.RepositoriesDoNotExposeIQueryable();

    [Fact]
    public void EF_Core_maps_the_aggregates_without_row_classes() => Conventions.AggregatesAreMappedDirectly();

    [Fact]
    public void No_query_goes_past_the_tenant_and_unit_filter() => Conventions.QueriesKeepTheIsolationFilters();

    [Fact]
    public void The_migrations_assembly_is_marked_for_the_Migrator() => Conventions.MigrationsAssemblyIsMarked();

    [Fact]
    public void The_migrations_are_numbered_in_their_names() => Conventions.MigrationsAreNumbered();

    [Fact]
    public void Folders_follow_the_aggregate_with_its_subfolders() => Conventions.FoldersFollowTheAggregate();

    [Fact]
    public void Booleans_read_as_questions() => Conventions.BooleansUseVerbPrefix();

    [Fact]
    public void Enums_are_strings_on_the_wire() => Conventions.EnumsAreStringsOnTheWire();

    [Fact]
    public void Permissions_are_module_area_action() =>
        Conventions.PermissionNamesFollowTheFormat(Payments.Domain.Shared.PaymentsNames.Module);

    [Fact]
    public void Every_domain_error_is_translated_in_every_app_language() =>
        Conventions.DomainErrorsAreTranslated(
            AppLanguages().ToDictionary(language => language, language => TextsOf(language).Keys));

    [Fact]
    public void Every_audit_key_has_a_text_with_only_values_it_carries() =>
        Conventions.AuditKeysAreTranslated(AppLanguages().ToDictionary(language => language, TextsOf));

    private static IEnumerable<string> AppLanguages()
    {
        using var stream = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "languages.json"));
        using var document = JsonDocument.Parse(stream);
        var languages = document.RootElement;
        return [
            languages.GetProperty("base").GetString()!,
            .. languages.GetProperty("extra").EnumerateArray().Select(language => language.GetString()!)
        ];
    }

    private static Dictionary<string, string> TextsOf(string locale)
    {
        // The test project copies every module's locales/*.json (see its csproj):
        // locales/<Module>/<project>/locales/<locale>.json.
        var path = Path.Combine(
            AppContext.BaseDirectory,
            "locales",
            "Payments",
            "Payments.Domain.Shared",
            "locales",
            $"{locale}.json");
        using var stream = File.OpenRead(path);
        using var document = JsonDocument.Parse(stream);
        return document.RootElement.EnumerateObject()
            .Where(property => property.Value.ValueKind == JsonValueKind.String)
            .ToDictionary(property => property.Name, property => property.Value.GetString()!);
    }
}
