using System.Text.RegularExpressions;

namespace Moderato.Hosting.Tests;

/// <summary>
/// The eject: the package page's section "What UseModerato does" lists exactly the public calls <c>UseModerato()</c>
/// makes, in order, with the calls of the BFF's sign-in pipeline in its place. Copying the list into <c>Program.cs</c>
/// replaces <c>UseModerato()</c>.
/// </summary>
public sealed partial class DocumentingTheEject
{
    private const string SignInUse = "UseAfterAuthentication";
    private const string SignInMap = "MapEndpoints";

    [Fact]
    public void The_page_lists_exactly_the_calls_UseModerato_makes_in_order()
    {
        var page = Read(
            "claude",
            "plugins",
            "moderato-dotnet",
            "skills",
            "packages",
            "references",
            "Moderato.Hosting.md");
        var section = Regex.Match(
            page,
            @"## What UseModerato does\r?\n(?<body>.*?)(\r?\n## |\z)",
            RegexOptions.Singleline).Groups["body"].Value;
        var useModerato = Method(
            Read("src", "dotnet", "Core", "Moderato.Hosting", "ModeratoHostingExtensions.cs"),
            "UseModerato");
        var bff = Read("src", "dotnet", "AspNetCore", "Moderato.AspNetCore.Bff", "BffSignInPipeline.cs");

        var code = Calls(useModerato)
            .SelectMany(call => call switch
            {
                SignInUse => Calls(Method(bff, SignInUse)),
                SignInMap => Calls(Method(bff, SignInMap)),
                _ => [call],
            })
            .ToList();

        Assert.NotEmpty(code);
        Assert.Equal(code, Calls(section));
    }

    private static List<string> Calls(string text) =>
        [.. CallPattern().Matches(text).Select(match => match.Groups["name"].Value)];

    private static string Method(string source, string name) =>
        Regex.Match(
            source,
            $@"public [^\n]*\b{name}\((?<body>.*?)\n    }}",
            RegexOptions.Singleline) is { Success: true } match
            ? match.Groups["body"].Value
            : throw new InvalidOperationException($"No method {name}.");

    private static string Read(params string[] path)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Moderato.slnx")))
                return File.ReadAllText(Path.Combine([dir.FullName, .. path]));
        }

        throw new InvalidOperationException("Moderato.slnx not found above the test output.");
    }

    [GeneratedRegex(@"\.(?<name>(Use|Map|Require)[A-Z]\w*)\(")]
    private static partial Regex CallPattern();
}
