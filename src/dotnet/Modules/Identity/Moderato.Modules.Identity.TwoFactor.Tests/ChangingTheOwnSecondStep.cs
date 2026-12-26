using System.Net;
using Moderato.Modules.Identity.TwoFactor;

namespace Moderato.Modules.Identity.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ChangingTheOwnSecondStep(
    SecondStepDatabase database
) : IClassFixture<SecondStepDatabase>
{
    private const string TwoFactor = SecondStepApp.TwoFactor;

    [Fact]
    public async Task Turning_it_on_or_off_needs_the_password_and_is_in_the_audit()
    {
        await using var app = await StartAsync();
        var user = await app.AddUserAsync();
        using var account = await app.SignedInAsync(user);
        var wrong = new { currentPassword = "wrong" };
        var right = new { currentPassword = SecondStepApp.Password };

        using var notStarted = await account.SendJsonAsync(HttpMethod.Post, $"{TwoFactor}/authenticator/start", wrong);
        _ = await app.SetUpAuthenticatorAsync(account);
        using var notOff = await account.SendJsonAsync(HttpMethod.Post, $"{TwoFactor}/turn-off", wrong);
        var isOn = (await app.ReadAsync(user)).TwoFactorEnabled;
        using var off = await account.SendJsonAsync(HttpMethod.Post, $"{TwoFactor}/turn-off", right);
        using var after = await app.SignedInAsync(user);

        await notStarted.AssertStatusAsync(HttpStatusCode.BadRequest);
        await notOff.AssertStatusAsync(HttpStatusCode.BadRequest);
        Assert.True(isOn);
        await off.AssertStatusAsync(HttpStatusCode.NoContent);
        var records = await database.Database.ReadOutboxAsync(
            "identity",
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.All(
            ["audit.security.two-factor-turned-on", "audit.security.two-factor-turned-off"],
            key => Assert.Contains(
                records,
                record => record.Body.TryGetProperty("scopeKey", out var scope) && scope.GetString() == key
                    && record.Body.GetProperty("entityId").GetString() == user.Id.ToString()));
    }

    [Fact]
    public async Task Nothing_changes_before_the_first_right_code_of_the_own_set_up()
    {
        await using var app = await StartAsync();
        var user = await app.AddUserAsync();
        var other = await app.AddUserAsync();
        using var account = await app.SignedInAsync(user);
        using var otherAccount = await app.SignedInAsync(other);
        var started = await SecondStepApp.PostAsync(
            otherAccount,
            $"{TwoFactor}/authenticator/start",
            new { currentPassword = SecondStepApp.Password });
        var setUpToken = started.GetProperty("setUpToken").GetString();
        var code = app.CodeNow(AuthenticatorApp.KeyOf(started.GetProperty("key").GetString()!));

        using var ofOther = await account.SendJsonAsync(
            HttpMethod.Post,
            $"{TwoFactor}/authenticator",
            new { setUpToken, code });
        using var wrong = await otherAccount.SendJsonAsync(
            HttpMethod.Post,
            $"{TwoFactor}/authenticator",
            new { setUpToken, code = "000000" });
        app.Time.Advance(TimeSpan.FromMinutes(16));
        using var late = await otherAccount.SendJsonAsync(
            HttpMethod.Post,
            $"{TwoFactor}/authenticator",
            new
            {
                setUpToken,
                code = app.CodeNow(AuthenticatorApp.KeyOf(started.GetProperty("key").GetString()!)),
            });

        Assert.All([ofOther, wrong, late], answer => Assert.Equal(HttpStatusCode.BadRequest, answer.StatusCode));
        Assert.False((await app.ReadAsync(user)).TwoFactorEnabled);
        Assert.False((await app.ReadAsync(other)).TwoFactorEnabled);
    }

    private Task<SecondStepApp> StartAsync() => SecondStepApp.StartAsync(
        database.Database.ConnectionString,
        identity => identity.AddTwoFactor("Test", ways => ways.UseRecoveryCodes()));
}
