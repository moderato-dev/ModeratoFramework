using System.Reflection;
using Microsoft.CodeAnalysis;

namespace Moderato.StronglyTypedValues.Generators.Tests;

/// <summary>
/// Every diagnostic links to its row in the package doc, which says why (the reason stays findable where it fires).
/// </summary>
public sealed class LinkingToTheReason
{
    [Fact]
    public void Every_diagnostic_links_to_its_row_in_the_package_doc()
    {
        const string doc =
            "claude/plugins/moderato-dotnet/skills/packages/references/Moderato.StronglyTypedValues.Generators.md";
        var descriptors = new[] { typeof(IdDiagnostics), typeof(ValueObjectDiagnostics) }
            .SelectMany(type => type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
            .Select(field => field.GetValue(null))
            .OfType<DiagnosticDescriptor>()
            .ToList();
        var text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, doc));

        Assert.NotEmpty(descriptors);
        Assert.All(descriptors, descriptor =>
        {
            Assert.Equal(
                $"https://github.com/moderato-dev/ModeratoFramework/blob/main/{doc}#{descriptor.Id}",
                descriptor.HelpLinkUri);
            Assert.Contains($"<a id=\"{descriptor.Id}\"></a>", text, StringComparison.Ordinal);
        });
    }
}
