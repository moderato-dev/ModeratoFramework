using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Moderato.Idempotency.Abstractions;

/// <summary>
/// An <c>Idempotency-Key</c> in its scope: the same key of another tenant, user or endpoint is another key.
/// <see cref="Id"/> is the fixed-length storage key of all four parts.
/// </summary>
public sealed record IdempotencyKey
{
    /// <summary>Creates the key.</summary>
    /// <param name="tenantId">The request's tenant; <see langword="null"/> = host scope.</param>
    /// <param name="userId">The request's user; <see langword="null"/> = anonymous.</param>
    /// <param name="endpoint">The endpoint: method and route pattern, e.g. <c>POST
    /// /customers/{customerId:long}/accounts</c>.</param>
    /// <param name="key">The header value.</param>
    /// <exception cref="ArgumentException"><paramref name="endpoint"/> or <paramref name="key"/> is blank.</exception>
    public IdempotencyKey(string? tenantId, string? userId, string endpoint, string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(endpoint);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        TenantId = tenantId;
        UserId = userId;
        Endpoint = endpoint;
        Key = key;
        Id = ComputeId(tenantId, userId, endpoint, key);
    }

    /// <summary>The request's tenant; <see langword="null"/> = host scope.</summary>
    public string? TenantId { get; }

    /// <summary>The request's user; <see langword="null"/> = anonymous.</summary>
    public string? UserId { get; }

    /// <summary>The endpoint: method and route pattern.</summary>
    public string Endpoint { get; }

    /// <summary>The <c>Idempotency-Key</c> header value.</summary>
    public string Key { get; }

    /// <summary>
    /// Storage key: lowercase hex SHA-256 (64 characters) of the length-prefixed parts; <see langword="null"/> ≠ empty.
    /// </summary>
    public string Id { get; }

    private static string ComputeId(params ReadOnlySpan<string?> parts)
    {
        var text = new StringBuilder();
        foreach (var part in parts)
        {
            text.Append(part is null
                ? "-"
                : string.Create(CultureInfo.InvariantCulture, $"{part.Length}:{part}")).Append('|');
        }

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }
}
