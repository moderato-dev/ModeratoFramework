using System.Text;
using Moderato.Modules.Identity.TwoFactor;

namespace Moderato.Modules.Identity.Tests;

public sealed class CalculatingCodes
{
    private static readonly byte[] Key = Encoding.ASCII.GetBytes("12345678901234567890");

    [Theory]
    [InlineData(59, "287082")]
    [InlineData(1111111109, "081804")]
    [InlineData(20000000000, "353130")]
    public void The_codes_are_those_of_RFC_6238(long seconds, string code)
    {
        Assert.Equal(code, Totp.CodeOf(Key, Totp.StepOf(DateTimeOffset.FromUnixTimeSeconds(seconds))));
    }

    [Fact]
    public void The_key_is_written_as_authenticator_apps_read_it()
    {
        Assert.Equal("GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ", Totp.ToBase32(Key));
    }

    [Fact]
    public void A_code_counts_one_step_early_or_late_and_never_again()
    {
        var now = DateTimeOffset.FromUnixTimeSeconds(1111111109);
        var step = Totp.StepOf(now);

        Assert.Equal(step, Totp.FindStep(Key, "081804", now.AddSeconds(30)));
        Assert.Equal(step, Totp.FindStep(Key, "081804", now.AddSeconds(-30)));
        Assert.Null(Totp.FindStep(Key, "081804", now.AddSeconds(90)));
        Assert.Null(Totp.FindStep(Key, "081804", now, after: step));
    }

    [Fact]
    public void A_recovery_code_is_stored_as_a_hash_of_this_user_and_works_however_it_is_typed()
    {
        var user = Guid.NewGuid();
        var codes = RecoveryCodes.Create();
        var hashes = RecoveryCodes.Join(user, codes);

        var left = RecoveryCodes.Without(hashes, user, codes[3].ToUpperInvariant().Replace('-', ' '));

        Assert.Equal(10, codes.Distinct().Count());
        Assert.DoesNotContain(codes[3], hashes, StringComparison.Ordinal);
        Assert.Equal(9, RecoveryCodes.CountOf(left!));
        Assert.Null(RecoveryCodes.Without(left!, user, codes[3]));
        Assert.Null(RecoveryCodes.Without(hashes, Guid.NewGuid(), codes[3]));
    }
}
