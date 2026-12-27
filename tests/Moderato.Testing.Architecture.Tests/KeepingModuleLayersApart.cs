using System.Reflection;
using Moderato.Testing.Architecture.Tests.Fixtures;
using Xunit;

namespace Moderato.Testing.Architecture.Tests;

public sealed class KeepingModuleLayersApart : IDisposable
{
    private const string Module = "Moderato.Modules.Notes";

    private readonly Sample _sample = new();

    public void Dispose() => _sample.Dispose();

    public static TheoryData<string> FrameworkModules =>
        [.. Directory.EnumerateFiles(AppContext.BaseDirectory, "Moderato.Modules.*.dll")
            .Select(file => Path.GetFileNameWithoutExtension(file))
            .Order(StringComparer.Ordinal)];

    [Theory]
    [MemberData(nameof(FrameworkModules))]
    public void Every_framework_module_keeps_its_layers_apart(string module) =>
        FrameworkConventions.ModuleLayersPointInwards(Assembly.Load(module));

    [Fact]
    public void The_audit_module_has_a_namespace_per_layer()
    {
        const string audit = "Moderato.Modules.Audit";

        var layers = Assembly.Load(audit).GetTypes()
            .Select(type => type.Namespace)
            .Where(name => name?.StartsWith($"{audit}.", StringComparison.Ordinal) == true)
            .Select(name => name![(audit.Length + 1)..].Split('.')[0])
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal);

        Assert.Equal(["Api", "Application", "Domain", "Infrastructure"], layers);
    }

    [Fact]
    public void Layers_that_only_see_the_layers_inside_them_conform()
    {
        AddProvider();
        var module = _sample.Add(Module, """
            namespace Moderato.Modules.Notes.Domain { public sealed class Note; }
            namespace Moderato.Modules.Notes.Application
            {
                public interface INoteStore { void Add(Domain.Note note); }
                public sealed class WriteNote(INoteStore store) { public void Handle() => store.Add(new Domain.Note()); }
            }
            namespace Moderato.Modules.Notes.Infrastructure
            {
                public sealed class NoteStore : Application.INoteStore
                {
                    public void Add(Domain.Note note) => new Microsoft.Data.SqlClient.SqlConnection().Open();
                }
            }
            namespace Moderato.Modules.Notes.Api
            {
                public sealed class WriteNoteEndpoint { public void Map(Application.WriteNote handler) => handler.Handle(); }
            }
            namespace Moderato.Modules.Notes
            {
                public sealed class NotesModule { public object Install() => new Infrastructure.NoteStore(); }
            }
            """);

        FrameworkConventions.ModuleLayersPointInwards(module);
    }

    [Fact]
    public void Types_the_compiler_adds_belong_to_no_layer()
    {
        var module = _sample.Add(Module, """
            using System.Collections.Generic;
            namespace Moderato.Modules.Notes.Domain
            {
                public sealed class Notes { public IReadOnlyList<string> Of(string note) => [note, .. new[] { note }]; }
            }
            """);

        FrameworkConventions.ModuleLayersPointInwards(module);
    }

    [Theory]
    [InlineData("Domain", "Application")]
    [InlineData("Domain", "Infrastructure")]
    [InlineData("Domain", "Api")]
    [InlineData("Application", "Infrastructure")]
    [InlineData("Application", "Api")]
    [InlineData("Infrastructure", "Api")]
    [InlineData("Api", "Infrastructure")]
    public void A_layer_that_sees_a_layer_outside_it_is_listed(string layer, string outer)
    {
        var module = _sample.Add(Module, $$"""
            namespace {{Module}}.{{outer}} { public sealed class Outer; }
            namespace {{Module}}.{{layer}} { public sealed class Inner { public object Make() => new {{outer}}.Outer(); } }
            """);

        var message = Violations.Of(() => FrameworkConventions.ModuleLayersPointInwards(module));

        Assert.Contains(
            $"{Module}.{layer}.Inner uses {Module}.{outer}.Outer: {layer} does not see {outer}",
            message,
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("public Infrastructure.Store? Field;")]
    [InlineData("public Infrastructure.Store? Property { get; set; }")]
    [InlineData("public void Method(System.Collections.Generic.List<Infrastructure.Store> stores) { }")]
    [InlineData("public object Create() => Infrastructure.Store.Open();")]
    [InlineData("public async Task RunAsync() { await Task.Yield(); Infrastructure.Store.Open(); }")]
    [InlineData("public System.Func<object> Lazy() => () => new Infrastructure.Store();")]
    [InlineData("public bool Is(object value) => value is Infrastructure.Store;")]
    [InlineData("public sealed class Nested : Infrastructure.Store;")]
    public void Every_way_to_use_a_type_counts(string member)
    {
        var module = _sample.Add(Module, $$"""
            using System.Threading.Tasks;
            namespace {{Module}}.Infrastructure { public class Store { public static object Open() => new(); } }
            namespace {{Module}}.Application { public sealed class Handler { {{member}} } }
            """);

        var message = Violations.Of(() => FrameworkConventions.ModuleLayersPointInwards(module));

        Assert.Contains(
            $"{Module}.Application.Handler uses {Module}.Infrastructure.Store",
            message,
            StringComparison.Ordinal);
    }

    [Fact]
    public void A_layer_that_sees_the_module_itself_is_listed()
    {
        var module = _sample.Add(Module, """
            namespace Moderato.Modules.Notes { public sealed class NotesModule; }
            namespace Moderato.Modules.Notes.Infrastructure { public sealed class Store { public NotesModule? Module; } }
            """);

        var message = Violations.Of(() => FrameworkConventions.ModuleLayersPointInwards(module));

        Assert.Contains("Store uses Moderato.Modules.Notes.NotesModule", message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(".Domain")]
    [InlineData(".Application")]
    [InlineData(".Api")]
    [InlineData("")]
    public void The_database_provider_outside_Infrastructure_is_listed(string layer)
    {
        AddProvider();
        var module = _sample.Add(Module, $$"""
            namespace {{Module}}.Infrastructure { public sealed class Store; }
            namespace {{Module}}{{layer}}
            {
                public sealed class Reader
                {
                    public void Read() => new Microsoft.Data.SqlClient.SqlConnection().Open();
                }
            }
            """);

        var message = Violations.Of(() => FrameworkConventions.ModuleLayersPointInwards(module));

        Assert.Contains(
            $"{Module}{layer}.Reader uses Microsoft.Data.SqlClient.SqlConnection: only Infrastructure uses the "
            + "database provider",
            message,
            StringComparison.Ordinal);
    }

    [Fact]
    public void A_namespace_that_is_no_layer_is_listed()
    {
        var module = _sample.Add(Module, """
            namespace Moderato.Modules.Notes.Domain { public sealed class Note; }
            namespace Moderato.Modules.Notes.Storage { public sealed class Store; }
            """);

        var message = Violations.Of(() => FrameworkConventions.ModuleLayersPointInwards(module));

        Assert.Contains(
            "Moderato.Modules.Notes.Storage.Store: Storage is not a layer",
            message,
            StringComparison.Ordinal);
    }

    [Fact]
    public void A_module_without_layers_keeps_its_one_folder()
    {
        AddProvider();
        var module = _sample.Add(Module, """
            namespace Moderato.Modules.Notes;
            public sealed class NotesModule
            {
                public void Install() => new Microsoft.Data.SqlClient.SqlConnection().Open();
            }
            """);

        FrameworkConventions.ModuleLayersPointInwards(module);
    }

    private void AddProvider() =>
        _sample.Add("Microsoft.Data.SqlClient", """
            namespace Microsoft.Data.SqlClient;
            public sealed class SqlConnection { public void Open() { } }
            """);
}
