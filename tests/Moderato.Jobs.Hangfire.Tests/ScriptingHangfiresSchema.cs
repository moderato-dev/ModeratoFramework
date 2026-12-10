namespace Moderato.Jobs.Hangfire.Tests;

/// <summary>The install script for pipelines that run SQL files.</summary>
public sealed class ScriptingHangfiresSchema
{
    [Fact]
    public void Scripts_the_tables_in_the_given_schema()
    {
        var script = HangfireJobsSchema.GetInstallScript("jobs_hf");

        Assert.Contains("[jobs_hf].[Job]", script, StringComparison.Ordinal);
        Assert.DoesNotContain("$(HangFireSchema)", script, StringComparison.Ordinal);
    }

    [Fact]
    public void Needs_the_schema_version_of_Hangfire_1_8()
    {
        Assert.Equal(9, HangfireJobsSchema.RequiredVersion);
    }
}
