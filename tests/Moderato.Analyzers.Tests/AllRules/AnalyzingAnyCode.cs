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

    [Fact]
    public void Every_rule_links_to_its_help_page()
    {
        var descriptors = AllAnalyzers.Instances.SelectMany(analyzer => analyzer.SupportedDiagnostics).ToList();

        Assert.NotEmpty(descriptors);
        Assert.All(descriptors, descriptor =>
        {
            Assert.Equal("Moderato", descriptor.Category);
            Assert.Equal("https://docs.example.com/analyzers/" + descriptor.Id, descriptor.HelpLinkUri);
        });
    }
}
