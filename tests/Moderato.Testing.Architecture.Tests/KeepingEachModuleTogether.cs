using Moderato.Testing.Architecture.Tests.Fixtures;
using Xunit;

namespace Moderato.Testing.Architecture.Tests;

public sealed class KeepingEachModuleTogether : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("moderato-modules-").FullName;

    public KeepingEachModuleTogether()
    {
        Project("src/Catalog/Catalog.Module");
        Project("src/Catalog/Catalog.Domain");
        Project("src/Catalog/Catalog.Domain.Tests");
        Project("src/Catalog/Catalog.IntegrationTests");
        Project("src/Ticketing.Host");
        Project("tests/Ticketing.ConventionTests");
        Project("tests/Ticketing.FlowTests");
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Projects_and_tests_inside_the_module_folder_conform() =>
        FrameworkConventions.ModulesKeepTheirProjectsTogether(_root);

    [Fact]
    public void Module_tests_under_tests_are_listed_with_the_folder_they_belong_in()
    {
        Project("tests/Catalog.Application.Tests");

        var message = Violations.Of(() => FrameworkConventions.ModulesKeepTheirProjectsTogether(_root));

        Assert.Contains(
            "tests/Catalog.Application.Tests/Catalog.Application.Tests.csproj: belongs in "
            + "src/Catalog/Catalog.Application.Tests/",
            message,
            StringComparison.Ordinal);
        Assert.Contains("1 violation(s)", message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("src/Catalog.Infrastructure.Payments")]
    [InlineData("src/Payments/Catalog.Infrastructure.Payments")]
    [InlineData("src/Modules/Catalog/Catalog.Infrastructure.Payments")]
    public void A_module_project_outside_the_module_folder_fails(string folder)
    {
        Project(folder);

        var message = Violations.Of(() => FrameworkConventions.ModulesKeepTheirProjectsTogether(_root));

        Assert.Contains("belongs in src/Catalog/Catalog.Infrastructure.Payments/", message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_module_whose_folder_lies_elsewhere_fails_as_a_whole()
    {
        Project("src/Modules/Payments/Payments.Module");
        Project("src/Modules/Payments/Payments.Domain.Tests");

        var message = Violations.Of(() => FrameworkConventions.ModulesKeepTheirProjectsTogether(_root));

        Assert.Contains("2 violation(s)", message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_module_whose_name_starts_with_another_module_name_has_its_own_folder()
    {
        Project("src/Catalog.Import/Catalog.Import.Module");
        Project("src/Catalog.Import/Catalog.Import.Domain");

        FrameworkConventions.ModulesKeepTheirProjectsTogether(_root);
    }

    [Fact]
    public void The_hosts_and_the_tests_of_an_app_named_like_its_module_stay_outside_the_module_folder()
    {
        Project("src/Catalog.Host");
        Project("src/Catalog.Worker");
        Project("src/Catalog.Migrator");
        Project("tests/Catalog.ConventionTests");
        Project("tests/Catalog.FlowTests");

        FrameworkConventions.ModulesKeepTheirProjectsTogether(_root);
    }

    [Fact]
    public void Build_output_and_agent_worktrees_are_not_checked()
    {
        Project("artifacts/Catalog.Domain");
        Project(".claude/worktrees/one/src/Catalog/Catalog.Domain");

        FrameworkConventions.ModulesKeepTheirProjectsTogether(_root);
    }

    [Fact]
    public void An_app_without_modules_conforms()
    {
        Directory.Delete(Path.Combine(_root, "src", "Catalog"), recursive: true);

        FrameworkConventions.ModulesKeepTheirProjectsTogether(_root);
    }

    [Fact]
    public void A_folder_without_projects_fails_instead_of_passing_unchecked()
    {
        var empty = Path.Combine(_root, "docs");
        Directory.CreateDirectory(empty);

        var message = Violations.Of(() => FrameworkConventions.ModulesKeepTheirProjectsTogether(empty));

        Assert.Contains("no project", message, StringComparison.Ordinal);
    }

    private void Project(string folder)
    {
        var path = Path.Combine(_root, folder);
        Directory.CreateDirectory(path);
        File.WriteAllText(Path.Combine(path, $"{Path.GetFileName(folder)}.csproj"), "<Project />");
    }
}
