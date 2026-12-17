using System.Reflection;
using System.Text.Json;
using Moderato.Testing.Architecture;
using ModeratoModule.Domain.Shared;

namespace ModeratoApp.ConventionTests;

/// <summary>The ModeratoModule module's architecture rules (architecture.md), checked on the compiled assemblies.</summary>
public sealed class FollowingTheModeratoModuleConventions
{
    private static readonly ModuleConventions Conventions = ModuleConventions.For(module => module
        .DomainShared(Assembly.Load("ModeratoModule.Domain.Shared"))
        .Domain(Assembly.Load("ModeratoModule.Domain"))
        .ApplicationContracts(Assembly.Load("ModeratoModule.Application.Contracts"))
        .Application(Assembly.Load("ModeratoModule.Application"))
//#if (hasIntegration)
        .Infrastructure(Assembly.Load("ModeratoModule.Infrastructure.Database"), Assembly.Load("ModeratoModule.Infrastructure.ModeratoIntegration"))
//#else
        .Infrastructure(Assembly.Load("ModeratoModule.Infrastructure.Database"))
//#endif
        .Api(Assembly.Load("ModeratoModule.Api"))
        .Module(Assembly.Load("ModeratoModule.Module"))
        .Migrations(Assembly.Load("ModeratoModule.Database.Migrations")));

    [Fact]
    public void The_domain_sees_only_the_BCL_and_the_framework_kernel() => Conventions.DomainIsPure();

    [Fact]
    public void Other_modules_are_reached_only_through_their_contracts() => Conventions.ModulesReferenceOnlyContracts();

    [Fact]
    public void Every_handler_takes_a_CancellationToken() => Conventions.HandlersTakeCancellationToken();

    [Fact]
    public void No_repository_port_or_contract_exposes_IQueryable() => Conventions.RepositoriesDoNotExposeIQueryable();

    [Fact]
    public void The_migrations_assembly_is_marked_for_the_Migrator() => Conventions.MigrationsAssemblyIsMarked();

    [Fact]
    public void Booleans_read_as_questions() => Conventions.BooleansUseVerbPrefix();

    [Fact]
    public void Permissions_are_module_area_action_in_kebab_case() => Conventions.PermissionNamesFollowTheFormat(ModeratoModuleNames.Module);

    [Fact]
    public void Every_domain_error_is_translated_in_English_and_Dutch() =>
        Conventions.DomainErrorsAreTranslated(new Dictionary<string, IEnumerable<string>>
        {
            ["en"] = KeysOf("en"),
            ["nl"] = KeysOf("nl"),
        });

    private static IEnumerable<string> KeysOf(string locale)
    {
        // The test project copies every module's locales/*.json (see its csproj): locales/<Module>/<project>/locales/<locale>.json.
        var path = Path.Combine(AppContext.BaseDirectory, "locales", "ModeratoModule", "ModeratoModule.Domain.Shared", "locales", $"{locale}.json");
        using var stream = File.OpenRead(path);
        using var document = JsonDocument.Parse(stream);
        return [.. document.RootElement.EnumerateObject().Select(property => property.Name)];
    }
}
