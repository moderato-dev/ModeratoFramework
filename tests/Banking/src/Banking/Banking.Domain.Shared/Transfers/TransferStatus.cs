using System.Text.Json.Serialization;

namespace Banking.Domain.Shared.Transfers;

/// <summary>Where a transfer is: Withdrawing → Depositing → Completed, or back through Refunding.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<TransferStatus>))]
public enum TransferStatus
{
    /// <summary>Waits for the sending account.</summary>
    Withdrawing,

    /// <summary>The money is withdrawn; waits for the receiving account.</summary>
    Depositing,

    /// <summary>The money arrived.</summary>
    Completed,

    /// <summary>The sending account refused; nothing moved.</summary>
    Refused,

    /// <summary>The sending account did not answer in time; a late withdrawal is given back.</summary>
    Expired,

    /// <summary>Waits for the sending account to take the money back.</summary>
    Refunding,

    /// <summary>The money is back on the sending account.</summary>
    Refunded,

    /// <summary>The sending account refused the refund; an employee decides.</summary>
    RefundRefused,
}
