using System.Reflection;

namespace Moderato.Testing.Architecture;

public sealed partial class ModuleConventions
{
    private const string IsolationRule = "No query goes past the tenant and unit filter: no IgnoreQueryFilters() "
        + "without the names of other filters, no raw SQL (ExecuteSql, SqlQuery, GetDbConnection, SqlConnection). "
            + "SQL that filters on its own keys on purpose: pass the type. A list over units, AcrossUnits(visible), "
                + "takes what the user may see from IUnitAccess: no VisibleUnits.Everywhere or Of.";

    private const string FilterExtensions = "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions";
    private const string RawSqlExtensions = "Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions";
    private const string SqlConnection = "Microsoft.Data.SqlClient.SqlConnection";

    private const string VisibleUnits = "Moderato.Units.Abstractions.VisibleUnits";

    // Matched by name: the rule needs no EF Core. TenantOwnership.QueryFilterName and UnitOwnership.QueryFilterName; a
    // unit filter continues with the name of its entity.
    private static readonly string[] IsolationFilters = ["Moderato.Tenant", "Moderato.Unit"];

    /// <summary>Rule: no Infrastructure type reads or writes past the filter on the tenant and the unit (ADR-0065): no
    /// <c>IgnoreQueryFilters()</c> that drops them, no raw SQL, no list over units with self-made <c>VisibleUnits</c>.
    /// <paramref name="filteredByHand"/> are types whose SQL names the tenant and the unit itself; say why there.
    /// </summary>
    /// <returns>This object, to chain.</returns>
    public ModuleConventions QueriesKeepTheIsolationFilters(params Type[] filteredByHand)
    {
        ArgumentNullException.ThrowIfNull(filteredByHand);
        var allowed = filteredByHand.ToHashSet();
        var infrastructure = TypesOf(Need(_assemblies.InfrastructureAssemblies, "Infrastructure", IsolationRule))
            .Select(type => (Type: type, Calls: TypeUsage.Calls(type).Where(call => PassesTheFilters(call, type))));
        var application = TypesOf(_assemblies.ApplicationAssemblies)
            .Select(type => (Type: type, Calls: TypeUsage.Calls(type).Where(MakesVisibleUnits)));
        var offenders = infrastructure.Concat(application)
            .Where(found => !allowed.Contains(TypeUsage.Outermost(found.Type)))
            .SelectMany(found => found.Calls
                .Select(call => $"{Describe(TypeUsage.Outermost(found.Type))} calls "
                    + $"{call.DeclaringType!.Name}.{call.Name}"));

        Convention.Require(IsolationRule, offenders);
        return this;
    }

    private static bool PassesTheFilters(MethodBase call, Type caller) => call.DeclaringType?.FullName switch
    {
        FilterExtensions => call.Name == "IgnoreQueryFilters"
            && (call.GetParameters().Length == 1 || NamesAnIsolationFilter(caller)),
        RawSqlExtensions => call.Name == "GetDbConnection"
            || call.Name.StartsWith("ExecuteSql", StringComparison.Ordinal)
            || call.Name.StartsWith("SqlQuery", StringComparison.Ordinal),
        SqlConnection => call.IsConstructor,
        _ => MakesVisibleUnits(call),
    };

    private static bool MakesVisibleUnits(MethodBase call) =>
        call.DeclaringType?.FullName == VisibleUnits && call.Name is ("Everywhere" or "Of");

    private static bool NamesAnIsolationFilter(Type type) => TypeUsage.Strings(type).Any(
        text => IsolationFilters.Any(
            filter => text == filter || text.StartsWith($"{filter}:", StringComparison.Ordinal)));
}
