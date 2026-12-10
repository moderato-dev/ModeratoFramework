using Xunit;

namespace Moderato.Testing.Architecture;

/// <summary>Turns the offenders of a rule into one xUnit failure that lists all of them.</summary>
internal static class Convention
{
    public static void Require(string rule, IEnumerable<string> offenders)
    {
        var list = offenders.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
        if (list.Count == 0)
            return;

        Assert.Fail($"Convention violated: {rule}{Environment.NewLine}"
            + string.Join(Environment.NewLine, list.Select(offender => $"  - {offender}"))
            + $"{Environment.NewLine}{list.Count} violation(s).");
    }

    public static string Needs(string layer, string rule) =>
        $"{rule} needs the {layer} assembly: configure it with ModuleConventions.For(module => module.{layer}(...)).";
}
