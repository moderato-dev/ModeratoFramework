namespace Moderato.Cli.Tests;

public sealed class MovingTheGeneratedFiles
{
    private static (TempFolder Root, string Staging) Generated()
    {
        var root = new TempFolder();
        root.Write(".moderato-new/README.md", "# generated");
        root.Write(".moderato-new/.gitignore", "bin/\nobj/\n");
        root.Write(".moderato-new/src/Program.cs", "return 0;");
        return (root, Path.Combine(root.Path, ".moderato-new"));
    }

    [Theory]
    [InlineData("README")]
    [InlineData("README.txt")]
    [InlineData("readme.md")]
    public void An_existing_readme_in_any_form_is_the_one_readme(string existing)
    {
        var (root, staging) = Generated();
        using (root)
        {
            root.Write(existing, "mine");

            TargetDirectory.MoveGenerated(staging, root.Path);

            Assert.Equal(
                [existing],
                Directory.EnumerateFiles(root.Path).Select(Path.GetFileName).Where(
                    n => n!.StartsWith("README", StringComparison.OrdinalIgnoreCase)));
            Assert.Equal("mine", File.ReadAllText(Path.Combine(root.Path, existing)));
        }
    }

    [Fact]
    public void An_existing_ignore_file_keeps_its_own_lines_after_the_generated_ones()
    {
        var (root, staging) = Generated();
        using (root)
        {
            root.Write(".gitignore", "obj/\n.idea/\n");

            TargetDirectory.MoveGenerated(staging, root.Path);

            Assert.Equal(
                "bin/\nobj/\n\n# Kept from the repository\n.idea/\n",
                File.ReadAllText(Path.Combine(root.Path, ".gitignore")));
        }
    }

    [Fact]
    public void Merging_the_ignore_file_again_on_a_rerun_changes_nothing()
    {
        var (root, staging) = Generated();
        using (root)
        {
            root.Write(".gitignore", "obj/\n.idea/\n");
            TargetDirectory.MoveGenerated(staging, root.Path);
            var once = File.ReadAllText(Path.Combine(root.Path, ".gitignore"));
            root.Write(".moderato-new/.gitignore", "bin/\nobj/\n");

            TargetDirectory.MoveGenerated(staging, root.Path);

            Assert.Equal(once, File.ReadAllText(Path.Combine(root.Path, ".gitignore")));
        }
    }

    [Fact]
    public void An_existing_attributes_file_keeps_its_lines_before_the_generated_ones_so_the_generated_rules_win()
    {
        var (root, staging) = Generated();
        using (root)
        {
            root.Write(".moderato-new/.gitattributes", "*.sh text eol=lf\n");
            root.Write(".gitattributes", "* text=auto\n");

            TargetDirectory.MoveGenerated(staging, root.Path);

            Assert.Equal(
                "# Kept from the repository\n* text=auto\n\n*.sh text eol=lf\n",
                File.ReadAllText(Path.Combine(root.Path, ".gitattributes")));
        }
    }

    [Fact]
    public void Merging_the_attributes_file_again_on_a_rerun_changes_nothing()
    {
        var (root, staging) = Generated();
        using (root)
        {
            root.Write(".moderato-new/.gitattributes", "*.sh text eol=lf\n");
            root.Write(".gitattributes", "* text=auto\n");
            TargetDirectory.MoveGenerated(staging, root.Path);
            var once = File.ReadAllText(Path.Combine(root.Path, ".gitattributes"));
            root.Write(".moderato-new/.gitattributes", "*.sh text eol=lf\n");

            TargetDirectory.MoveGenerated(staging, root.Path);

            Assert.Equal(once, File.ReadAllText(Path.Combine(root.Path, ".gitattributes")));
        }
    }

    [Fact]
    public void An_existing_ignore_file_with_windows_line_endings_keeps_its_lines_once()
    {
        var (root, staging) = Generated();
        using (root)
        {
            root.Write(".moderato-new/.gitignore", "bin/\nobj/\n");
            root.Write(".gitignore", "obj/\r\n.idea/\r\n");

            TargetDirectory.MoveGenerated(staging, root.Path);

            Assert.Equal(
                "bin/\nobj/\n\n# Kept from the repository\n.idea/\n",
                File.ReadAllText(Path.Combine(root.Path, ".gitignore")));
        }
    }

    [Fact]
    public void The_staging_folder_is_gone_afterwards()
    {
        var (root, staging) = Generated();
        using (root)
        {
            TargetDirectory.MoveGenerated(staging, root.Path);

            Assert.False(Directory.Exists(staging));
            Assert.True(File.Exists(Path.Combine(root.Path, "src", "Program.cs")));
        }
    }
}
