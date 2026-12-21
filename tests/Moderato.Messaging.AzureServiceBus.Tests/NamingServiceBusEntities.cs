namespace Moderato.Messaging.AzureServiceBus.Tests;

public sealed class NamingServiceBusEntities
{
    private const string Long = "notifications.payments.payment-succeeded-with-strong-customer-authentication.v1";

    [Fact]
    public void Keeps_a_name_that_fits_the_limit()
    {
        Assert.Equal(
            "orders.payments.payment-succeeded.v1",
            ServiceBusNames.Fit("orders.payments.payment-succeeded.v1", ServiceBusNames.MaxSubscriptionNameLength));
    }

    [Fact]
    public void Shortens_a_long_name_to_the_limit_with_a_hash_of_the_full_name()
    {
        var shortened = ServiceBusNames.Fit(Long, ServiceBusNames.MaxSubscriptionNameLength);

        Assert.True(shortened.Length <= ServiceBusNames.MaxSubscriptionNameLength);
        Assert.Matches("^notifications\\.payments\\.payment-succeeded-[0-9a-f]{8}$", shortened);
    }

    [Fact]
    public void Gives_the_same_short_name_on_every_machine_and_version()
    {
        // Entity names live in Azure (Bicep) and in the emulator config: the shortening must never change.
        Assert.Equal(
            "notifications.payments.payment-succeeded-7d849589",
            ServiceBusNames.Fit(Long, ServiceBusNames.MaxSubscriptionNameLength));
    }

    [Fact]
    public void Gives_different_short_names_to_long_names_that_start_the_same()
    {
        var first = ServiceBusNames.Fit(Long, ServiceBusNames.MaxSubscriptionNameLength);
        var second = ServiceBusNames.Fit(
            Long.Replace(".v1", ".v2", StringComparison.Ordinal),
            ServiceBusNames.MaxSubscriptionNameLength);

        Assert.NotEqual(first, second);
    }

    [Fact]
    public void Never_puts_a_separator_before_the_hash()
    {
        // The cut falls right after a '.': Service Bus names end with a letter or digit, and '.-' reads badly.
        var shortened = ServiceBusNames.Fit(
            "abcdefghij.abcdefghij.abcdefghij.abcdefg.klmnopqrstuvwxyz",
            ServiceBusNames.MaxSubscriptionNameLength);

        Assert.Matches("^abcdefghij\\.abcdefghij\\.abcdefghij\\.abcdefg-[0-9a-f]{8}$", shortened);
    }

    [Fact]
    public void Gives_a_long_partition_key_a_session_id_within_the_limit()
    {
        var key = new string('k', 200);

        Assert.True(
            ServiceBusNames.Fit(key, ServiceBusNames.MaxSessionIdLength).Length <= ServiceBusNames.MaxSessionIdLength);
    }
}
