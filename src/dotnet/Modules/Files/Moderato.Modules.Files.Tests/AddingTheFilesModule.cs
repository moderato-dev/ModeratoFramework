using Microsoft.Extensions.Hosting;
using Moderato.Migrations;
using Moderato.Modularity;

namespace Moderato.Modules.Files.Tests;

public sealed class AddingTheFilesModule
{
    [Fact]
    public void It_migrates_in_the_Files_database() =>
        Assert.Equal(["Files"], new MigratorBuilder().AddFiles().Steps.Select(step => step.ConnectionStringName));

    [Fact]
    public void It_needs_the_modules_that_use_it_and_a_database()
    {
        var builder = Host.CreateEmptyApplicationBuilder(settings: null);

        var noModule = Assert.Throws<InvalidOperationException>(
            () => builder.AddFilesModule(files => files.UseSqlServerConnectionString("Files")));
        var noDatabase = Assert.Throws<InvalidOperationException>(
            () => builder.AddFilesModule(files => files.UsedBy("events")));
        var noSettings = Assert.Throws<InvalidOperationException>(() => builder.AddModule<FilesModule>());

        Assert.Contains("UsedBy", noModule.Message, StringComparison.Ordinal);
        Assert.Contains("UseSqlServerConnectionString", noDatabase.Message, StringComparison.Ordinal);
        Assert.Contains("AddFilesModule", noSettings.Message, StringComparison.Ordinal);
    }
}
