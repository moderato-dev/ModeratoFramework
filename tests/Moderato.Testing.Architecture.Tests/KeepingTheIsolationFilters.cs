using System.Reflection;
using Moderato.Testing.Architecture.Tests.Fixtures;
using Xunit;

namespace Moderato.Testing.Architecture.Tests;

public sealed class KeepingTheIsolationFilters : IDisposable
{
    private readonly Sample _sample = new();

    // Stand-ins with the names of EF Core: the rule matches by name.
    public KeepingTheIsolationFilters() =>
        _sample.Add("EntityFrameworkStandIn", """
            using System.Collections.Generic;
            namespace Microsoft.EntityFrameworkCore
            {
                public static class EntityFrameworkQueryableExtensions
                {
                    public static string IgnoreQueryFilters(this string query) => query;
                    public static string IgnoreQueryFilters(this string query, ICollection<string> names) => query;
                }
                public static class RelationalDatabaseFacadeExtensions
                {
                    public static int ExecuteSqlRawAsync(this string database, string sql) => 0;
                    public static int SqlQuery(this string database, string sql) => 0;
                    public static int GetDbConnection(this string database) => 0;
                    public static int SetCommandTimeout(this string database, int seconds) => 0;
                }
            }
            namespace Moderato.Units.Abstractions
            {
                public sealed class VisibleUnits
                {
                    public static VisibleUnits Everywhere() => new();
                    public static VisibleUnits Of(params int[] units) => new();
                    public bool Contains(int unit) => true;
                }
            }
            """);

    public void Dispose() => _sample.Dispose();

    private Assembly Infrastructure(string types) => _sample.Add("Board.Infrastructure.Database", $$"""
        using System;
        using System.Threading.Tasks;
        using Microsoft.EntityFrameworkCore;
        namespace Board.Infrastructure
        {
            {{types}}
        }
        """);

    [Fact]
    public void Ignoring_other_filters_by_name_conforms()
    {
        var infrastructure = Infrastructure("""
            public sealed class ItemRepository
            {
                public string Deleted() => "Items".IgnoreQueryFilters(["SoftDelete"]);
                public int Slow() => "Items".SetCommandTimeout(60);
            }
            """);

        ModuleConventions.For(module => module.Infrastructure(infrastructure)).QueriesKeepTheIsolationFilters();
    }

    [Fact]
    public void Every_way_past_the_filters_is_listed()
    {
        var infrastructure = Infrastructure("""
            public sealed class EveryFilter { public string Read() => "Items".IgnoreQueryFilters(); }
            public sealed class TheUnitFilter { public string Read() => "Items".IgnoreQueryFilters(["Moderato.Unit"]); }
            public sealed class OneUnitFilter
            {
                public string Read() => "Items".IgnoreQueryFilters(["Moderato.Unit:Board.Item"]);
            }
            public sealed class TheTenantFilter
            {
                public string Read() => "Items".IgnoreQueryFilters(["Moderato.Tenant"]);
            }
            public sealed class RawWrite
            {
                public async Task Run() { await Task.Yield(); "db".ExecuteSqlRawAsync("DELETE"); }
            }
            public sealed class RawRead { public Func<int> Run => () => "db".SqlQuery("SELECT"); }
            public sealed class OwnConnection { public int Open() => "db".GetDbConnection(); }
            """);

        var message = Violations.Of(() =>
            ModuleConventions.For(module => module.Infrastructure(infrastructure)).QueriesKeepTheIsolationFilters());

        Assert.All(
            [
                "EveryFilter",
                "TheUnitFilter",
                "OneUnitFilter",
                "TheTenantFilter",
                "RawWrite",
                "RawRead",
                "OwnConnection",
            ],
            name => Assert.Contains($"Board.Infrastructure.{name} calls", message, StringComparison.Ordinal));
    }

    [Fact]
    public void A_list_over_units_never_makes_its_own_filter_on_what_the_user_may_see()
    {
        var infrastructure = Infrastructure("""
            public sealed class AskedAccess
            {
                public bool Read(Moderato.Units.Abstractions.VisibleUnits visible) => visible.Contains(1);
            }
            public sealed class EveryUnit
            {
                public object Read() => Moderato.Units.Abstractions.VisibleUnits.Everywhere();
            }
            public sealed class ChosenUnits
            {
                public object Read() => Moderato.Units.Abstractions.VisibleUnits.Of(1, 2);
            }
            """);
        var application = _sample.Add("Board.Application", """
            namespace Board.Application
            {
                public sealed class EveryItemHandler
                {
                    public object Handle() => Moderato.Units.Abstractions.VisibleUnits.Everywhere();
                }
            }
            """);

        var message = Violations.Of(() => ModuleConventions
            .For(module => module.Application(application).Infrastructure(infrastructure))
            .QueriesKeepTheIsolationFilters());

        Assert.All(
            ["Infrastructure.EveryUnit", "Infrastructure.ChosenUnits", "Application.EveryItemHandler"],
            name => Assert.Contains($"Board.{name} calls VisibleUnits.", message, StringComparison.Ordinal));
        Assert.DoesNotContain("AskedAccess", message, StringComparison.Ordinal);
    }

    [Fact]
    public void Sql_that_filters_by_hand_on_purpose_conforms()
    {
        var infrastructure = Infrastructure("""
            public sealed class Totals { public Func<int> Run => () => "db".SqlQuery("SELECT"); }
            """);

        ModuleConventions.For(module => module.Infrastructure(infrastructure))
            .QueriesKeepTheIsolationFilters(infrastructure.GetType("Board.Infrastructure.Totals")!);
    }
}
