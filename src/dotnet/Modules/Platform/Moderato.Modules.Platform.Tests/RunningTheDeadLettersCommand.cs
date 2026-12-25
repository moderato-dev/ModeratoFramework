using Moderato.Modules.Platform.Tests.Fixtures;

namespace Moderato.Modules.Platform.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class RunningTheDeadLettersCommand(
    PlatformDatabase database
) : IClassFixture<PlatformDatabase>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static async Task<(int Code, string Output)> RunAsync(PlatformApp app, params string[] arguments)
    {
        using var output = new StringWriter();
        var code = await DeadLettersCommand.RunAsync(app.Services, arguments, output, Token);
        return (code, output.ToString());
    }

    [Fact]
    public async Task The_list_prints_a_line_per_dead_letter_without_content_or_field_values()
    {
        await using var app = await PlatformApp.StartAsync(database.ConnectionString);

        var (code, output) = await RunAsync(app, "list");

        Assert.Equal(0, code);
        Assert.Contains("message-1", output, StringComparison.Ordinal);
        Assert.Contains("job-7", output, StringComparison.Ordinal);
        Assert.DoesNotContain("BE68539007547034", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Replaying_delivers_the_message_once_and_is_in_the_audit_without_a_user()
    {
        await using var app = await PlatformApp.StartAsync(database.ConnectionString);

        var first = await RunAsync(app, "replay", "message", "message-1");
        var second = await RunAsync(app, "replay", "message", "message-1");

        Assert.Equal((0, 1), (first.Code, second.Code));
        Assert.Equal(["message-1"], app.DeadLetters.Replayed);
        var audit = Assert.Single(await app.AuditAsync());
        Assert.Equal(
            ("audit.platform.dead-letter-replayed", "message-1", null),
            (audit.ScopeKey, audit.EntityId, audit.UserId));
    }

    [Fact]
    public async Task An_unknown_dead_letter_gives_exit_code_1()
    {
        await using var app = await PlatformApp.StartAsync(database.ConnectionString);

        var (code, _) = await RunAsync(app, "replay", "job", "job-404");

        Assert.Equal(1, code);
        Assert.Empty(await app.AuditAsync());
    }

    [Theory]
    [InlineData("replay")]
    [InlineData("replay", "message")]
    [InlineData("replay", "mail", "message-1")]
    [InlineData("explode")]
    public async Task Wrong_arguments_give_exit_code_2_and_the_usage(params string[] arguments)
    {
        await using var app = await PlatformApp.StartAsync(database.ConnectionString);

        var (code, output) = await RunAsync(app, arguments);

        Assert.Equal(2, code);
        Assert.Contains("Usage:", output, StringComparison.Ordinal);
        Assert.Empty(app.DeadLetters.Replayed);
    }
}
