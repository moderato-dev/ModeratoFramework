using System.Text.Json.Serialization;

namespace Banking.Domain.Shared.Transfers;

/// <summary>A booking a transfer asks an account for.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<TransferEntry>))]
public enum TransferEntry
{
    /// <summary>Take the amount from the sending account.</summary>
    Withdrawal,

    /// <summary>Put it on the receiving account.</summary>
    Deposit,

    /// <summary>Give it back to the sending account.</summary>
    Refund,
}
