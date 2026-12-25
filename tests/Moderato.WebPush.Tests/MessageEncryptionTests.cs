using Xunit;
using System.Security.Cryptography;
using System.Text;
using B64 = System.Buffers.Text.Base64Url;

namespace Moderato.WebPush.Tests;

public sealed class MessageEncryptionTests
{
    // RFC 8291, section 5 and appendix A.
    private const string Browser_Public =
        "BCVxsr7N_eNgVRqvHtD0zTZsEc6-VV-JvLexhqUzORcxaOzi6-AYWXvTBHm4bjyPjs7Vd8pZGH6SRpkNtoIAiw4";
    private const string Sender_Private = "yfWPiYE-n46HLnH0KqZOF1fJJU3MYrct3AELtAQ-oRw";
    private const string Sender_Public =
        "BP4z9KsN6nGRTbVYI_c7VJSPQTBtkgcy27mlmlMoZIIgDll6e3vCYLocInmYWAmS6TlzAC8wEqKK6PBru3jl7A8";
    private const string Expected =
        "DGv6ra1nlYgDCS1FRnbzlwAAEABBBP4z9KsN6nGRTbVYI_c7VJSPQTBtkgcy27mlmlMoZIIgDll6e3vCYLocIn"
        + "mYWAmS6TlzAC8wEqKK6PBru3jl7A_"
        
        + "yl95bQpu6cVPTpK4Mqgkf1CXztLVBSt2Ks3oZwbuwXPXLWyouBWLVWGNWQexSgSxsj_Qulcy4a-fN";

    [Fact]
    public void Encrypting_the_worked_example_of_RFC_8291_gives_exactly_the_same_bytes()
    {
        var subscription = new WebPushSubscription(
            "https://push.example.net/push/JzLQ3raZJfFBR0aqvOMsLrt54w4rJUsV",
            Browser_Public,
            "BTBZMqHH6r4Tts7J_aSIgg");
        var senderPublic = B64.DecodeFromChars(Sender_Public);
        using var sender = ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            D = B64.DecodeFromChars(Sender_Private),
            Q = new ECPoint { X = senderPublic[1..33], Y = senderPublic[33..65] },
        });
        var plain = Encoding.UTF8.GetBytes("When I grow up, I want to be a watermelon");

        var salt = B64.DecodeFromChars("DGv6ra1nlYgDCS1FRnbzlw");

        var body = MessageEncryption.Encrypt(plain, subscription, sender, salt);

        Assert.Equal(Expected, B64.EncodeToString(body));
    }

    [Fact]
    public void A_message_encrypted_by_the_package_is_decrypted_by_the_browser()
    {
        using var browser = Browser.Create();
        var message = Encoding.UTF8.GetBytes("Nieuwe melding: factuur 42 \u2713");

        var body = MessageEncryption.Encrypt(message, browser.Subscription());

        Assert.Equal(message, browser.Decrypt(body));
    }

    [Fact]
    public void A_changed_message_is_refused()
    {
        using var browser = Browser.Create();
        var body = MessageEncryption.Encrypt("hello"u8.ToArray(), browser.Subscription());
        body[^1] ^= 1;

        Assert.ThrowsAny<CryptographicException>(() => browser.Decrypt(body));
    }

    [Fact]
    public void Every_message_has_a_new_sender_key_and_salt()
    {
        using var browser = Browser.Create();
        var first = MessageEncryption.Encrypt("same"u8.ToArray(), browser.Subscription());
        var second = MessageEncryption.Encrypt("same"u8.ToArray(), browser.Subscription());

        Assert.NotEqual(first[..16], second[..16]);
        Assert.NotEqual(first[21..86], second[21..86]);
    }

    [Fact]
    public void The_longest_message_fits_a_body_of_4096_bytes()
    {
        using var browser = Browser.Create();
        var longest = new byte[MessageEncryption.MaxPayloadBytes];

        var body = MessageEncryption.Encrypt(longest, browser.Subscription());

        Assert.Equal(4096, body.Length);
        Assert.Throws<ArgumentException>(
            () => MessageEncryption.Encrypt(new byte[longest.Length + 1], browser.Subscription()));
    }
}
