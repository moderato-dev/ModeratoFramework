using Microsoft.AspNetCore.Authorization.Infrastructure;

namespace Payments.Application.Payments;

public static class PaymentOperations
{
    public static OperationAuthorizationRequirement Read { get; } = new() { Name = nameof(Read) };
}
