using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Bff;
using Moderato.Contracts;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ChangingTheOwnAccount(
    AccountDatabase database
) : IClassFixture<AccountDatabase>
{
    private const string OtherPassword = "Battery-staple-2";
    private const string Sessions = "/api/moderato/identity/account/sessions";

    private static readonly byte[] Png =
        [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52, 0, 0, 0, 1, 0, 0, 0, 1];

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_saved_profile_is_there_at_once_on_the_page_in_the_session_and_for_the_other_modules()
    {
        await using var app = await StartAsync();
        using var browser = await SignInAsync(app, "save@contoso.test");
        var before = await AccountApp.AccountOfAsync(browser);

        using var saved = await AccountApp.SaveAsync(
            browser,
            before.Version,
            " Ada Lovelace ",
            "nl",
            "Europe/Brussels",
            new() { ["jobTitle"] = "Teller" });

        await saved.AssertStatusAsync(HttpStatusCode.OK);
        var account = await AccountApp.AccountOfAsync(browser);
        Assert.Equal(
            ("Ada Lovelace", "nl", "Europe/Brussels", 1L),
            (account.Name, account.Language, account.TimeZone, account.Version));
        Assert.Equal(["en", "nl"], account.Languages.Order());
        var user = await AccountApp.UserOfAsync(browser);
        Assert.Equal(("Ada Lovelace", "nl"), (user.Name, user.Language));
        await using var scope = app.Services.CreateAsyncScope();
        var profile = await scope.ServiceProvider.GetRequiredService<IUserProfiles>().FindAsync(
            Guid.Parse(user.Sub),
            Cancel);
        Assert.Equal(("Teller", "Europe/Brussels"), (profile!.Fields["jobTitle"], profile.TimeZone));
    }

    [Fact]
    public async Task A_field_of_the_app_has_its_label_limit_and_value_in_the_api()
    {
        await using var app = await StartAsync();
        using var browser = await SignInAsync(app, "field@contoso.test");
        using var saved = await AccountApp.SaveAsync(browser, 0, fields: new() { ["jobTitle"] = "Teller" });

        var field = Assert.Single((await AccountApp.AccountOfAsync(browser)).Fields);

        Assert.Equal(
            ("jobTitle", "Job title", 20, true, "Teller"),
            (field.Key, field.Label, field.MaxLength, field.IsRequired, field.Value));
    }

    [Theory]
    [InlineData("", null, null, "jobTitle", "Teller", "identity.profile-name-invalid")]
    [InlineData("Ada", "xx", null, "jobTitle", "Teller", "identity.language-unknown")]
    [InlineData("Ada", null, "Romance Standard Time", "jobTitle", "Teller", "identity.time-zone-unknown")]
    [InlineData("Ada", null, null, "jobTitle", " ", "identity.profile-field-invalid")]
    [InlineData("Ada", null, null, "jobTitle", "more than twenty characters", "identity.profile-field-invalid")]
    [InlineData("Ada", null, null, "salary", "1", "identity.profile-field-invalid")]
    public async Task A_wrong_value_is_refused(
        string name,
        string? language,
        string? timeZone,
        string field,
        string value,
        string code)
    {
        await using var app = await StartAsync();
        using var browser = await SignInAsync(app, $"wrong-{Guid.NewGuid():N}@contoso.test");

        using var refused = await AccountApp.SaveAsync(
            browser,
            0,
            name,
            language,
            timeZone,
            new() { [field] = value });

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        // An empty name stops at the request itself, before the rule.
        if (name.Length > 0)
            Assert.Contains(code, await refused.Content.ReadAsStringAsync(Cancel), StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_older_version_does_not_overwrite_a_newer_one()
    {
        await using var app = await StartAsync();
        using var browser = await SignInAsync(app, "stale@contoso.test");
        using var first = await SaveJobAsync(browser, 0, "Teller");

        using var stale = await SaveJobAsync(browser, 0, "Manager");

        await first.AssertStatusAsync(HttpStatusCode.OK);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
    }

    [Fact]
    public async Task Another_password_ends_every_session_and_signs_in_from_then_on()
    {
        const string userName = "password@contoso.test";
        await using var app = await StartAsync();
        using var browser = await SignInAsync(app, userName);
        using var phone = await app.SignInAsync(userName);

        using var changed = await ChangePasswordAsync(browser, AccountApp.Password, OtherPassword);

        await changed.AssertStatusAsync(HttpStatusCode.NoContent);
        using var here = await browser.FetchAsync(BffDefaults.UserPath);
        using var there = await phone.FetchAsync(BffDefaults.UserPath);
        Assert.Equal((HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized), (here.StatusCode, there.StatusCode));
        using var again = await app.SignInAsync(userName, OtherPassword);
    }

    [Fact]
    public async Task The_own_sign_ins_are_listed_and_one_ends_alone_or_all_end_together()
    {
        const string userName = "sessions@contoso.test";
        await using var app = await StartAsync();
        using var browser = await SignInAsync(app, userName);
        app.Time.Advance(TimeSpan.FromSeconds(1));
        using var phone = await app.SignInAsync(userName);

        using var listed = await browser.FetchAsync("/api/moderato/identity/account/sessions");
        await listed.AssertStatusAsync(HttpStatusCode.OK);
        var items = (await listed.JsonAsync()).GetProperty("items");
        var phoneSession = items.EnumerateArray().Select(item => item.GetProperty("userSessionId").GetGuid()).First();
        Assert.True(items.GetArrayLength() >= 2);

        using var ended = await browser.FetchAsync(
            $"/api/moderato/identity/account/sessions/{phoneSession}", HttpMethod.Delete);
        await ended.AssertStatusAsync(HttpStatusCode.NoContent);
        using var everywhere = await browser.FetchAsync("/api/moderato/identity/account/sessions", HttpMethod.Delete);

        await everywhere.AssertStatusAsync(HttpStatusCode.NoContent);
        using var here = await browser.FetchAsync(BffDefaults.UserPath);
        using var there = await phone.FetchAsync(BffDefaults.UserPath);
        Assert.Equal((HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized), (here.StatusCode, there.StatusCode));
    }

    [Fact]
    public async Task This_device_is_marked_and_stays_signed_in_when_the_others_end()
    {
        const string userName = "others@contoso.test";
        await using var app = await StartAsync();
        using var browser = await SignInAsync(app, userName);
        app.Time.Advance(TimeSpan.FromSeconds(1));
        using var phone = await app.SignInAsync(userName);

        var before = await OpenSessionsAsync(browser);
        using var ended = await browser.FetchAsync($"{Sessions}?keepCurrent=true", HttpMethod.Delete);

        await ended.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Equal([false, true], before.Select(session => session.IsCurrent));
        Assert.True(Assert.Single(await OpenSessionsAsync(browser)).IsCurrent);
        using var there = await phone.FetchAsync(BffDefaults.UserPath);
        Assert.Equal(HttpStatusCode.Unauthorized, there.StatusCode);
    }

    [Fact]
    public async Task The_session_id_of_another_user_ends_nothing()
    {
        await using var app = await StartAsync();
        using var browser = await SignInAsync(app, "curious@contoso.test");
        using var stranger = await SignInAsync(app, "stranger@contoso.test");
        var session = Assert.Single(await OpenSessionsAsync(stranger));

        using var ended = await browser.FetchAsync($"{Sessions}/{session.UserSessionId}", HttpMethod.Delete);

        await ended.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Single(await OpenSessionsAsync(stranger));
    }

    private static async Task<IReadOnlyList<UserSessionItem>> OpenSessionsAsync(Browser browser)
    {
        using var response = await browser.FetchAsync($"{Sessions}?isOpen=true");
        await response.AssertStatusAsync(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<PagedResult<UserSessionItem>>(Cancel))!.Items;
    }

    [Theory]
    [InlineData("Not-the-password-9", OtherPassword, "identity.password-wrong")]
    [InlineData(AccountApp.Password, AccountApp.Password, "identity.password-unchanged")]
    [InlineData(AccountApp.Password, "short", "identity.new-password-refused")]
    public async Task A_refused_password_changes_nothing(string current, string next, string code)
    {
        await using var app = await StartAsync();
        using var browser = await SignInAsync(app, $"refused-{Guid.NewGuid():N}@contoso.test");

        using var refused = await ChangePasswordAsync(browser, current, next);

        await refused.AssertStatusAsync(HttpStatusCode.BadRequest);
        Assert.Contains(code, await refused.Content.ReadAsStringAsync(Cancel), StringComparison.Ordinal);
        using var me = await browser.FetchAsync(BffDefaults.UserPath);
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
    }

    [Fact]
    public async Task Guessing_the_current_password_locks_it()
    {
        await using var app = await StartAsync();
        using var browser = await SignInAsync(app, "guess@contoso.test");
        for (var attempt = 0; attempt < 5; attempt++)
            using (await ChangePasswordAsync(browser, "Not-the-password-9", OtherPassword))
            {
            }

        using var refused = await ChangePasswordAsync(browser, AccountApp.Password, OtherPassword);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.StatusCode);
    }

    [Fact]
    public async Task An_uploaded_image_is_the_avatar_until_it_is_removed()
    {
        await using var app = await StartAsync();
        using var browser = await SignInAsync(app, "avatar@contoso.test");
        var fileId = await AccountApp.UploadAvatarAsync(browser, Png);

        using var set = await AccountApp.SendAsync(browser, HttpMethod.Put, "/avatar", new { fileId });

        await set.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Equal(new OwnAvatar { FileId = fileId }, (await AccountApp.AccountOfAsync(browser)).Avatar);
        await app.RelayAsync();
        Assert.Equal(
            new OwnAvatar { FileId = fileId, FileName = "ada.png", Size = Png.Length },
            (await AccountApp.AccountOfAsync(browser)).Avatar);
        using var image = await AccountApp.SendAsync(browser, HttpMethod.Get, "/avatar");
        Assert.Equal(Png, await image.Content.ReadAsByteArrayAsync(Cancel));
        using var removed = await AccountApp.SendAsync(browser, HttpMethod.Delete, "/avatar");
        await removed.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Null((await AccountApp.AccountOfAsync(browser)).Avatar);
        using var gone = await AccountApp.SendAsync(browser, HttpMethod.Get, "/avatar");
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
    }

    [Fact]
    public async Task The_avatar_has_a_small_copy_once_the_file_is_in()
    {
        await using var app = await StartAsync();
        using var browser = await SignInAsync(app, "thumbnail@contoso.test");
        using var bitmap = new SkiaSharp.SKBitmap(300, 200);
        bitmap.Erase(SkiaSharp.SKColors.Green);
        using var picture = SkiaSharp.SKImage.FromBitmap(bitmap);
        var fileId = await AccountApp.UploadAvatarAsync(browser, picture.Encode().ToArray());
        using var set = await AccountApp.SendAsync(browser, HttpMethod.Put, "/avatar", new { fileId });
        await set.AssertStatusAsync(HttpStatusCode.NoContent);

        using var placeholder = await AccountApp.SendAsync(browser, HttpMethod.Get, "/avatar/thumbnail");
        await app.RelayAsync();
        using var thumbnail = await AccountApp.SendAsync(browser, HttpMethod.Get, "/avatar/thumbnail");

        Assert.Equal(HttpStatusCode.NotFound, placeholder.StatusCode);
        await thumbnail.AssertStatusAsync(HttpStatusCode.OK);
        Assert.Equal("image/webp", thumbnail.Content.Headers.ContentType?.MediaType);
        using var codec = SkiaSharp.SKCodec.Create(
            new MemoryStream(await thumbnail.Content.ReadAsByteArrayAsync(Cancel)));
        Assert.Equal((96, 64), (codec.Info.Width, codec.Info.Height));
    }

    private Task<AccountApp> StartAsync() => AccountApp.StartAsync(database.Database.ConnectionString);

    private static async Task<Browser> SignInAsync(AccountApp app, string userName)
    {
        await app.AddLocalAccountAsync(userName);
        return await app.SignInAsync(userName);
    }

    private static Task<HttpResponseMessage> SaveJobAsync(Browser browser, long version, string job) =>
        AccountApp.SaveAsync(browser, version, fields: new() { ["jobTitle"] = job });

    private static Task<HttpResponseMessage> ChangePasswordAsync(
        Browser browser,
        string currentPassword,
        string newPassword) =>
        AccountApp.SendAsync(browser, HttpMethod.Post, "/password", new { currentPassword, newPassword });
}
