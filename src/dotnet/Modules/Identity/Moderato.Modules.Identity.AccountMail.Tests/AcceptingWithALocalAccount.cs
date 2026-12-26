using System.Net;

namespace Moderato.Modules.Identity.AccountMail.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class AcceptingWithALocalAccount(
    MailDatabase database
) : IClassFixture<MailDatabase>
{
    private const string NewPassword = "Battery-staple-2";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(InvitationAcceptance.OnlyInvitedAddress, true)]
    [InlineData(InvitationAcceptance.AnyoneWithLink, false)]
    public async Task The_person_chooses_a_password_and_has_the_roles_at_once(
        InvitationAcceptance acceptedBy,
        bool isConfirmed)
    {
        await using var app = await StartAsync(acceptedBy);
        var email = NewEmail();
        var token = await InviteAsync(app, email, "admin");
        using var visitor = app.Visitor();

        var page = await OpenAsync(visitor, token);
        using var accepted = await AcceptAsync(visitor, token, NewPassword);

        Assert.Equal((email, null), (page.Email, page.SignInPath));
        Assert.NotNull(page.PasswordRules);
        await accepted.AssertStatusAsync(HttpStatusCode.NoContent);
        using var browser = await app.SignInAsync(email, NewPassword);
        Assert.Equal(["admin"], await app.RolesOfAsync(email));
        var account = (await app.FindByNameAsync(email))!;
        Assert.Equal(("Ada Lovelace", isConfirmed), (account.DisplayName, account.EmailConfirmed));
    }

    [Theory]
    [InlineData("weak", "PasswordTooShort")]
    [InlineData("P@ssw0rd", "PasswordBreached")]
    public async Task A_refused_password_keeps_the_link(string password, string rule)
    {
        await using var app = await StartAsync();
        var email = NewEmail();
        var token = await InviteAsync(app, email);
        using var visitor = app.Visitor();

        using var refused = await AcceptAsync(visitor, token, password);

        await refused.AssertStatusAsync(HttpStatusCode.BadRequest);
        Assert.Contains(rule, await refused.Content.ReadAsStringAsync(Cancel), StringComparison.Ordinal);
        Assert.Null(await app.FindByNameAsync(email));
        using var accepted = await AcceptAsync(visitor, token, NewPassword);
        await accepted.AssertStatusAsync(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Of_several_people_with_one_link_only_the_first_gets_an_account()
    {
        await using var app = await StartAsync();
        var token = await InviteAsync(app, NewEmail());

        var answers = await Task.WhenAll(Enumerable.Range(0, 4).Select(async _ =>
        {
            using var visitor = app.Visitor();
            using var answer = await AcceptAsync(visitor, token, NewPassword);
            return answer.StatusCode;
        }));

        Assert.Single(answers, HttpStatusCode.NoContent);
        Assert.Equal(3, answers.Count(status => status == HttpStatusCode.BadRequest));
    }

    [Fact]
    public async Task An_address_that_got_an_account_meanwhile_gives_the_message_of_every_other_link()
    {
        await using var app = await StartAsync();
        var email = NewEmail();
        var token = await InviteAsync(app, email);
        await app.AddLocalAccountAsync(email);
        using var visitor = app.Visitor();

        using var taken = await AcceptAsync(visitor, token, NewPassword);
        using var unknown = await AcceptAsync(visitor, InvitationToken.Create(), NewPassword);

        Assert.Equal(
            await CodeAndTextAsync(unknown),
            await CodeAndTextAsync(taken));
    }

    [Fact]
    public async Task Nobody_invites_with_a_role_that_has_more_rights()
    {
        await using var app = await StartAsync();
        using var admin = await SignInAsAdminAsync(app);

        using var refused = await TryInviteAsync(admin, NewEmail(), "boss");

        await refused.AssertStatusAsync(HttpStatusCode.UnprocessableEntity);
        using var choices = await admin.FetchAsync("/api/moderato/identity/invitations/choices");
        Assert.Equal(
            ["admin"],
            (await choices.Content.ReadFromJsonAsync<InvitationChoicesResponse>(Cancel))!.Roles.Select(
                role => role.Role));
    }

    private static string NewEmail() => $"{Guid.NewGuid():N}@contoso.test";

    private static async Task<(string?, string?)> CodeAndTextAsync(HttpResponseMessage response)
    {
        await response.AssertStatusAsync(HttpStatusCode.BadRequest);
        var problem = await response.JsonAsync();
        return (problem.GetProperty("code").GetString(), problem.GetProperty("detail").GetString());
    }

    private static async Task<Browser> SignInAsAdminAsync(MailApp app)
    {
        var name = NewEmail();
        await app.GiveRoleAsync(await app.AddLocalAccountAsync(name), "admin");
        return await app.SignInAsync(name);
    }

    private static Task<HttpResponseMessage> TryInviteAsync(Browser admin, string email, params string[] roles) =>
        admin.SendJsonAsync(HttpMethod.Post, "/api/moderato/identity/invitations", new { email, roles });

    private static async Task<string> InviteAsync(MailApp app, string email, params string[] roles)
    {
        using var admin = await SignInAsAdminAsync(app);
        using var invited = await TryInviteAsync(admin, email, roles);
        await invited.AssertStatusAsync(HttpStatusCode.NoContent);
        return MailLink.Of(app.Mails.Queued.Last(mail => mail.Recipient.Address == email)).Fragment[1..];
    }

    private static async Task<OpenInvitationResponse> OpenAsync(Browser visitor, string token)
    {
        using var opened = await MailApp.PostAsync(visitor, "/invitation", new { token });
        await opened.AssertStatusAsync(HttpStatusCode.OK);
        return (await opened.Content.ReadFromJsonAsync<OpenInvitationResponse>(Cancel))!;
    }

    private static Task<HttpResponseMessage> AcceptAsync(Browser visitor, string token, string newPassword) =>
        MailApp.PostAsync(
            visitor,
            "/invitation/accept",
            new { token, displayName = "Ada Lovelace", newPassword });

    private Task<MailApp> StartAsync(
        InvitationAcceptance acceptedBy = InvitationAcceptance.OnlyInvitedAddress) =>
        MailApp.StartAsync(database.Database.ConnectionString, invitations: acceptedBy);
}
