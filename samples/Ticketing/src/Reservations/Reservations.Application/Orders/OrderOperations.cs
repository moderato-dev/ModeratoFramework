using Microsoft.AspNetCore.Authorization.Infrastructure;

namespace Reservations.Application.Orders;

/// <summary>What a caller does with an order; <see cref="OrderAuthorizationHandler"/> decides who may.</summary>
public static class OrderOperations
{
    /// <summary>Read the order.</summary>
    public static OperationAuthorizationRequirement Read { get; } = new() { Name = nameof(Read) };

    /// <summary>Change the order: discount, checkout, cancel.</summary>
    public static OperationAuthorizationRequirement Change { get; } = new() { Name = nameof(Change) };
}
