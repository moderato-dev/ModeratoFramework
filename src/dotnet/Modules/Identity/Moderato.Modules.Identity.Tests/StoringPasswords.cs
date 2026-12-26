using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Modules.Identity.Infrastructure;

namespace Moderato.Modules.Identity.Tests;

public sealed class StoringPasswords
{
    private const string Password = "Correct-horse-1";
    private const string Other = "another-secret-of-this-environment-2";

    private static readonly IdentityModuleUser User = new("ada");

    [Fact]
    public void A_password_is_stored_with_Argon2id_an_own_salt_and_the_version_of_the_pepper()
    {
        using var services = Build(TestPepper.Settings);
        var hasher = Hasher(services);

        var hash = hasher.HashPassword(User, Password);

        Assert.StartsWith("$argon2id$v=19$m=19456,t=2,p=1,keyid=v1$", hash, StringComparison.Ordinal);
        Assert.NotEqual(hash, hasher.HashPassword(User, Password));
        Assert.Equal(PasswordVerificationResult.Success, hasher.VerifyHashedPassword(User, hash, Password));
        Assert.Equal(PasswordVerificationResult.Failed, hasher.VerifyHashedPassword(User, hash, "Wrong-horse-1"));
    }

    [Fact]
    public void Pbkdf2_is_a_choice_for_FIPS()
    {
        using var services = Build(TestPepper.Settings.With("Algorithm", "Pbkdf2"));
        var hasher = Hasher(services);

        var hash = hasher.HashPassword(User, Password);

        Assert.StartsWith("$pbkdf2-sha512$i=210000,keyid=v1$", hash, StringComparison.Ordinal);
        Assert.Equal(PasswordVerificationResult.Success, hasher.VerifyHashedPassword(User, hash, Password));
        Assert.Equal(PasswordVerificationResult.Failed, hasher.VerifyHashedPassword(User, hash, "Wrong-horse-1"));
    }

    [Theory]
    [InlineData("Argon2id")]
    [InlineData("Pbkdf2")]
    public void Without_the_right_pepper_the_right_password_does_not_match(string algorithm)
    {
        using var services = Build(TestPepper.Settings.With("Algorithm", algorithm));
        using var thief = Build(TestPepper.Of("v1", ("v1", Other)).With("Algorithm", algorithm));

        var hash = Hasher(services).HashPassword(User, Password);

        Assert.Equal(PasswordVerificationResult.Failed, Hasher(thief).VerifyHashedPassword(User, hash, Password));
    }

    [Fact]
    public void Hashes_of_Identity_an_older_pepper_or_other_costs_are_right_but_stored_again()
    {
        using var before = Build(TestPepper.Settings);
        using var after = Build(TestPepper.Of("v2", ("v1", TestPepper.Secret), ("v2", Other)));
        using var costlier = Build(TestPepper.Settings.With("Argon2Iterations", "3"));
        var native = new PasswordHasher<IdentityModuleUser>().HashPassword(User, Password);
        var old = Hasher(before).HashPassword(User, Password);

        Assert.Equal(
            PasswordVerificationResult.SuccessRehashNeeded,
            Hasher(before).VerifyHashedPassword(User, native, Password));
        Assert.Equal(
            PasswordVerificationResult.Failed,
            Hasher(before).VerifyHashedPassword(User, native, "Wrong-horse-1"));
        Assert.Equal(
            PasswordVerificationResult.SuccessRehashNeeded,
            Hasher(after).VerifyHashedPassword(User, old, Password));
        Assert.Equal(
            PasswordVerificationResult.SuccessRehashNeeded,
            Hasher(costlier).VerifyHashedPassword(User, old, Password));
        Assert.Contains("keyid=v2$", Hasher(after).HashPassword(User, Password), StringComparison.Ordinal);
    }

    [Fact]
    public void A_pepper_that_is_gone_is_an_error_until_the_app_retires_it()
    {
        using var before = Build(TestPepper.Settings);
        using var gone = Build(TestPepper.Of("v2", ("v2", Other)));
        using var retired = Build(TestPepper.Of("v2", ("v2", Other)).With("RetiredPeppers:0", "v1"));
        var hash = Hasher(before).HashPassword(User, Password);

        var exception = Assert.Throws<InvalidOperationException>(
            () => Hasher(gone).VerifyHashedPassword(User, hash, Password));

        Assert.Contains("Peppers:v1", exception.Message, StringComparison.Ordinal);
        Assert.Equal(PasswordVerificationResult.Failed, Hasher(retired).VerifyHashedPassword(User, hash, Password));
    }

    [Fact]
    public void Without_a_pepper_no_password_is_stored()
    {
        using var services = Build([]);

        var exception = Assert.Throws<InvalidOperationException>(() => Hasher(services).HashPassword(User, Password));

        Assert.Contains("Moderato:Identity:Passwords:Peppers:v1", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_app_can_keep_its_own_hasher()
    {
        var own = new PasswordHasher<IdentityModuleUser>();
        var builder = WebApplication.CreateSlimBuilder();
        builder.Services.AddSingleton<IPasswordHasher<IdentityModuleUser>>(own);
        builder.Services.AddAuthentication();
        builder.AddIdentityModule(identity => identity.UseSqlServer("Server=none"));
        using var services = builder.Services.BuildServiceProvider();

        Assert.Same(own, Hasher(services));
    }

    private static IPasswordHasher<IdentityModuleUser> Hasher(ServiceProvider services) =>
        services.GetRequiredService<IPasswordHasher<IdentityModuleUser>>();

    private static ServiceProvider Build(Dictionary<string, string?> settings)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Configuration.AddInMemoryCollection(settings);
        builder.Services.AddAuthentication();
        builder.AddIdentityModule(identity => identity.UseSqlServer("Server=none"));
        return builder.Services.BuildServiceProvider();
    }
}
