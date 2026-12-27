using System.Reflection;
using Moderato.Testing.Architecture.Tests.Fixtures;
using Xunit;

namespace Moderato.Testing.Architecture.Tests;

public sealed class AuditKeysTranslated : IDisposable
{
    private const string Placed = "audit.orders.placed";
    private const string Cancelled = "audit.orders.cancelled";

    private readonly Sample _sample = new();
    private readonly Assembly _application;

    public AuditKeysTranslated() =>
        _application = _sample.Add("Shop.Application", """
            using System;
            using System.Threading.Tasks;
            namespace Shop.Application.Orders
            {
                public interface IAudits
                {
                    IDisposable Begin(string key, params (string Name, object Value)[] values);
                }
                public sealed class PlaceOrderHandler(IAudits audits)
                {
                    public async Task HandleAsync(int[] seats)
                    {
                        using var audit = audits.Begin("audit.orders.placed", ("seats", seats.Length));
                        await Task.Yield();
                    }
                }
                public sealed class CancelOrderHandler(IAudits audits)
                {
                    public async Task HandleAsync()
                    {
                        using var audit = audits.Begin("audit.orders.cancelled");
                        await Task.Yield();
                    }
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
            "nl: audit.orders.cancelled (Shop.Application.Orders.CancelOrderHandler) has no text",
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

    private ModuleConventions Conventions => ModuleConventions.For(module => module.Application(_application));

    private void Check(Dictionary<string, string> texts) => Conventions.AuditKeysAreTranslated(
        new Dictionary<string, Dictionary<string, string>> { ["nl"] = texts });
}
