using System.Reflection;

namespace Moderato.Testing.Architecture;

public sealed partial class ModuleConventions
{
    private const string IsolationRule = "No query goes past the tenant and unit filter: no IgnoreQueryFilters() "
        + "without the names of other filters, no raw SQL (ExecuteSql, SqlQuery, GetDbConnection, SqlConnection). "
            + "SQL that filters on its own keys on purpose: pass the type.";

    private const string FilterExtensions = "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions";
    private const string RawSqlExtensions = "Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions";
    private const string SqlConnection = "Microsoft.Data.SqlClient.SqlConnection";

    // Matched by name: the rule needs no EF Core. TenantOwnership.QueryFilterName and UnitOwnership.QueryFilterName.
    private static readonly string[] IsolationFilters = ["Moderato.Tenant", "Moderato.Unit"];

    /// <summary>Rule: no Infrastructure type reads or writes past the filter on the tenant and the unit (ADR-0065): no
    /// <c>IgnoreQueryFilters()</c> that drops them, no raw SQL. <paramref name="filteredByHand"/> are types whose SQL
    /// names the tenant and the unit itself; say why there.</summary>
    /// <returns>This object, to chain.</returns>
    public ModuleConventions QueriesKeepTheIsolationFilters(params Type[] filteredByHand)
    {
        ArgumentNullException.ThrowIfNull(filteredByHand);
        var allowed = filteredByHand.ToHashSet();
        var offenders = TypesOf(Need(_assemblies.InfrastructureAssemblies, "Infrastructure", IsolationRule))
            .Where(type => !allowed.Contains(TypeUsage.Outermost(type)))
            .SelectMany(type => TypeUsage.Calls(type)
                .Where(call => PassesTheFilters(call, type))
                .Select(call => $"{Describe(TypeUsage.Outermost(type))} calls {call.DeclaringType!.Name}.{call.Name}"));

        Convention.Require(IsolationRule, offenders);
        return this;
    }

    private static bool PassesTheFilters(MethodBase call, Type caller) => call.DeclaringType?.FullName switch
    {
        FilterExtensions => call.Name == "IgnoreQueryFilters"
            && (call.GetParameters().Length == 1 || TypeUsage.Strings(caller).Intersect(IsolationFilters).Any()),
        RawSqlExtensions => call.Name == "GetDbConnection"
            || call.Name.StartsWith("ExecuteSql", StringComparison.Ordinal)
            || call.Name.StartsWith("SqlQuery", StringComparison.Ordinal),
        SqlConnection => call.IsConstructor,
        _ => false,
    };
}
