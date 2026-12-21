namespace Payments.Application.Contracts;

/// <summary>
/// The module's permissions: each is an authorization policy of the same name (<c>AddPermissions</c>) and a
/// <c>permission</c>
/// claim value, <c>&lt;module&gt;.&lt;area&gt;.&lt;action&gt;</c>. Flat constants: nested public types trip CA1034.
/// </summary>
public static class PaymentsPermissions
{
    /// <summary>Read every payment of the tenant (back office): a payment by order, the list.</summary>
    public const string Read = "payments.read";

    /// <summary>Refund a payment (back office).</summary>
    public const string Refund = "payments.refund";

    /// <summary>Every permission of the module, for <c>AddPermissions</c>: add each new constant here.</summary>
    public static IReadOnlyList<string> All { get; } =
        [
            Read,
            Refund
        ];
}
