namespace Moderato.Cli.Tests;

public sealed class RefusingANonEmptyDirectory
{
    [Fact]
    public void A_fresh_repository_counts_as_empty()
    {
        using var folder = new TempFolder();
        folder.Write(".git/HEAD", "ref: refs/heads/main");
        folder.Write("README.md", "# Ticketing");
        folder.Write("LICENSE");
        folder.Write("LICENSE.md");
        folder.Write(".gitignore", "bin/");
        folder.Write(".gitattributes", "* text=auto");
        folder.Write(".moderato-new/left-over.txt");

        Assert.Empty(TargetDirectory.Blockers(folder.Path));
    }

    [Fact]
    public void Any_other_file_or_folder_blocks_in_name_order()
    {
        using var folder = new TempFolder();
        folder.Write("src/Program.cs");
        folder.Write(".editorconfig");

        Assert.Equal([".editorconfig", "src"], TargetDirectory.Blockers(folder.Path));
    }

    [Fact]
    public void A_missing_directory_counts_as_empty()
    {
        using var folder = new TempFolder();

        Assert.Empty(TargetDirectory.Blockers(Path.Combine(folder.Path, "Ticketing")));
    }
}
