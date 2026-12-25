using System.Reflection;
using Moderato.Testing.Architecture.Tests.Fixtures;
using Xunit;

namespace Moderato.Testing.Architecture.Tests;

public sealed class AuditKeysTranslated : IDisposable
{
    private const string Placed = "audit.orders.placed";
    private const string Cancelled = "audit.orders.cancelled";

    private readonly Sample _sample = new();
    private readonly Assembly _api;

    public AuditKeysTranslated() =>
        _api = _sample.Add("Shop.Api", """
            using System;
            using System.Collections.Generic;
            namespace Shop.Api.Orders
            {
                public static class Audit
                {
                    public static void Audited<T>(string key, Func<T, Dictionary<string, object>> values) { }
                    public static void Audited(string key) { }
                }
                public static class PlaceOrderEndpoint
                {
                    public static void Map() =>
                        Audit.Audited("audit.orders.placed", (int[] seats) => new() { ["seats"] = seats.Length });
                }
                public static class CancelOrderEndpoint
                {
                    public static void Map() => Audit.Audited("audit.orders.cancelled");
                }
                public static class ReadableErrors
                {
                    public static string Code() => "audit.record-unreadable";
                }
            }
            """);

    public void Dispose() => _sample.Dispose();

    [Fact]
    public void Texts_whose_values_are_carried_conform() => Check(new()
    {
        [Placed] = "{seats, plural, one {# seat} other {{seats} seats}} ordered",
        [Placed + ".short"] = "Order placed",
        [Cancelled] = "Order cancelled",
    });

    [Fact]
    public void A_key_without_a_text_is_listed_with_its_locale_and_class()
    {
        var message = Violations.Of(() => Check(new() { [Placed] = "Order placed" }));

        Assert.Contains(
            "nl: audit.orders.cancelled (Shop.Api.Orders.CancelOrderEndpoint) has no text",
            message,
            StringComparison.Ordinal);
        Assert.DoesNotContain(Placed, message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(Cancelled)]
    [InlineData(Cancelled + ".short")]
    public void A_value_the_action_does_not_carry_is_listed(string textKey)
    {
        var texts = new Dictionary<string, string> { [Placed] = "Order placed", [Cancelled] = "Order cancelled" };
        texts[textKey] = "Order cancelled: {reason}";

        var message = Violations.Of(() => Check(texts));

        Assert.Contains("does not carry {reason}", message, StringComparison.Ordinal);
        Assert.Contains($"'{textKey}'", message, StringComparison.Ordinal);
    }

    [Fact]
    public void No_locales_at_all_is_a_failure_not_a_pass() => Violations.Of(() =>
        Conventions.AuditKeysAreTranslated(new Dictionary<string, Dictionary<string, string>>()));

    private ModuleConventions Conventions => ModuleConventions.For(module => module.Api(_api));

    private void Check(Dictionary<string, string> texts) => Conventions.AuditKeysAreTranslated(
        new Dictionary<string, Dictionary<string, string>> { ["nl"] = texts });
}
