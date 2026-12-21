using Microsoft.AspNetCore.Authorization.Infrastructure;

namespace Reservations.Application.Orders;

public static class OrderOperations
{
    public static OperationAuthorizationRequirement Read { get; } = new() { Name = nameof(Read) };
    public static OperationAuthorizationRequirement Change { get; } = new() { Name = nameof(Change) };
}
