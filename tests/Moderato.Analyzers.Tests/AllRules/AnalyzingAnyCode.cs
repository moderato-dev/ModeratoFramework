using Moderato.Analyzers.Tests.Infrastructure;
using Moderato.Analyzers.Tests.Results;

namespace Moderato.Analyzers.Tests.AllRules;

public sealed class AnalyzingAnyCode
{
    public static TheoryData<string> ModuleProjects =>
        ["Banking.Domain", "Banking.Application", "Banking.Api", "Banking.Infrastructure.Database", "Banking.Domain.Tests"];

    [Theory]
    [MemberData(nameof(ModuleProjects))]
    public async Task Reports_nothing_on_the_documented_Banking_sample(string assemblyName)
    {
        var (diagnostics, exceptions) = await AllAnalyzers.RunAsync(assemblyName, BankingSample.All);

        Assert.Empty(exceptions);
        Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task Never_throws_on_incomplete_code_while_typing()
    {
        var (_, exceptions) = await AllAnalyzers.RunAsync("Banking.Domain", """
            public sealed record Broken( : DomainError(
            public union U(Missing, ;
            public sealed class Handler(TimeProvider time
            {
                public Result<int, > Open(bool flag)
                {
                    var r = Unknown.Call(;
                    if (r.IsFailure return r.;
                    _ = r.Value
                    var x = r switch { Missing m => , _ => };
                    switch (r) { case : }
                    DateTimeOffset.
                    return r.Value.;
                }
                public IQueryable< Query() =>
                public bool
            """);

        Assert.Empty(exceptions);
    }

    // The reason behind a rule stays findable where the rule fires: its row in the package doc, which cites the ADR.
    [Fact]
    public void Every_rule_links_to_its_row_in_the_package_doc()
    {
        const string doc = "claude/plugins/moderato-dotnet/skills/packages/references/Moderato.Analyzers.md";
        var descriptors = AllAnalyzers.Instances.SelectMany(analyzer => analyzer.SupportedDiagnostics).ToList();
        var text = File.ReadAllText(Path.Combine(RepositoryRoot(), doc));

        Assert.NotEmpty(descriptors);
        Assert.All(descriptors, descriptor =>
        {
            var anchor = descriptor.Id;
            Assert.Equal("Moderato", descriptor.Category);
            Assert.Equal($"https://github.com/moderato-dev/ModeratoFramework/blob/main/{doc}#{anchor}", descriptor.HelpLinkUri);
            Assert.Contains($"<a id=\"{anchor}\"></a>", text, StringComparison.Ordinal);
        });
    }

    private static string RepositoryRoot([System.Runtime.CompilerServices.CallerFilePath] string path = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, "..", "..", ".."));
}
