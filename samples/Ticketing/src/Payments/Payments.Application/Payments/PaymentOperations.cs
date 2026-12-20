using Microsoft.AspNetCore.Authorization.Infrastructure;

namespace Payments.Application.Payments;

/// <summary>What a caller does with a payment; <see cref="PaymentAuthorizationHandler"/> decides who may.</summary>
public static class PaymentOperations
{
    /// <summary>Read the payment.</summary>
    public static OperationAuthorizationRequirement Read { get; } = new() { Name = nameof(Read) };
}
