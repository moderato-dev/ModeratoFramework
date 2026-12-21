using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Moderato.Contracts;
using Xunit;

namespace Moderato.Testing.Integration;

/// <summary>
/// xUnit assertions for the integration test scenario table: status (failure shows the body), <c>Location</c>, Problem
/// Details by <c>code</c>, validation fields, <c>ETag</c>, paging metadata.
/// </summary>
public static class HttpResponseAssertions
{
    private const string ProblemJson = "application/problem+json";

    /// <summary>Fails unless the status is <paramref name="expected"/>; the message shows the response body.</summary>
    /// <param name="response">The response.</param>
    /// <param name="expected">The expected status.</param>
    /// <returns>A task that completes when the status was checked.</returns>
    public static async Task AssertStatusAsync(this HttpResponseMessage response, HttpStatusCode expected)
    {
        ArgumentNullException.ThrowIfNull(response);
        if (response.StatusCode == expected)
            return;

        var body = await response.Content.ReadAsStringAsync(
            TestContext.Current.CancellationToken).ConfigureAwait(false);
        Assert.Fail(
            $"Expected {(int)expected} {expected}, got {(int)response.StatusCode} {response.StatusCode}. Body: {body}");
    }

    /// <summary>Fails unless the status is 201 with a <c>Location</c>.</summary>
    /// <param name="response">The response.</param>
    /// <returns>The <c>Location</c>.</returns>
    public static async Task<Uri> AssertCreatedAsync(this HttpResponseMessage response)
    {
        await response.AssertStatusAsync(HttpStatusCode.Created).ConfigureAwait(false);
        return response.Headers.Location ?? throw Failure("201 Created without a Location header.");
    }

    /// <summary>
    /// Fails unless the response is Problem Details (<c>application/problem+json</c>) with this status and, when given,
    /// this <c>code</c> (a business rule's error code).
    /// </summary>
    /// <param name="response">The response.</param>
    /// <param name="status">The expected status.</param>
    /// <param name="code">The expected <c>code</c>; <see langword="null"/> = not checked.</param>
    /// <returns>The problem; read <c>code</c>, <c>parameters</c> and <c>traceId</c> with
    /// <see cref="ProblemDetailsExtensions"/>.</returns>
    public static async Task<HttpValidationProblemDetails> AssertProblemAsync(
        this HttpResponseMessage response,
        HttpStatusCode status,
        string? code = null)
    {
        await response.AssertStatusAsync(status).ConfigureAwait(false);
        Assert.Equal(ProblemJson, response.Content.Headers.ContentType?.MediaType);

        var problem = await response.Content
            .ReadFromJsonAsync<HttpValidationProblemDetails>(
                JsonSerializerOptions.Web,
                TestContext.Current.CancellationToken)
            .ConfigureAwait(false) ?? throw Failure("The Problem Details body is empty.");
        Assert.Equal((int)status, problem.Status);
        if (code is not null)
            Assert.Equal(code, problem.GetCode());
        return problem;
    }

    /// <summary>Fails unless the response is a 400 validation problem with an error for each field.</summary>
    /// <param name="response">The response.</param>
    /// <param name="fields">The fields that must have an error (others may too).</param>
    /// <returns>The problem with its <c>errors</c>.</returns>
    public static async Task<HttpValidationProblemDetails> AssertValidationProblemAsync(
        this HttpResponseMessage response,
        params IEnumerable<string> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        var problem = await response.AssertProblemAsync(HttpStatusCode.BadRequest).ConfigureAwait(false);
        foreach (var field in fields)
        {
            if (!problem.Errors.ContainsKey(field))
                Assert.Fail(
                    $"No validation error for '{field}'. Errors for: {string.Join(", ", problem.Errors.Keys)}.");
        }

        return problem;
    }

    /// <summary>Fails unless the response has an <c>ETag</c>.</summary>
    /// <param name="response">The response.</param>
    /// <returns>The <c>ETag</c>, to send back as <c>If-None-Match</c> or <c>If-Match</c>.</returns>
    public static EntityTagHeaderValue AssertETag(this HttpResponseMessage response)
    {
        ArgumentNullException.ThrowIfNull(response);
        return response.Headers.ETag ?? throw Failure(
            $"No ETag header on {(int)response.StatusCode} {response.StatusCode}.");
    }

    /// <summary>Fails unless the status is 200; reads the page with its metadata.</summary>
    /// <typeparam name="T">The item type.</typeparam>
    /// <param name="response">The response of a list or <c>QUERY</c> endpoint.</param>
    /// <param name="cancellationToken">Cancels reading.</param>
    /// <returns>The page: items, page, page size, total items, total pages.</returns>
    [SuppressMessage(
        "ApiDesign",
        "RS0026",
        Justification = "Mirrors ReadFromJsonAsync (with and without options); both overloads ship together, so no "
            + "binary break.")]
    public static Task<PagedResult<T>> ReadPageAsync<T>(
        this HttpResponseMessage response,
        CancellationToken cancellationToken = default) =>
        response.ReadPageAsync<T>(JsonSerializerOptions.Web, cancellationToken);

    /// <summary>
    /// Fails unless the status is 200; reads the page with the app's JSON options: items whose types need extra
    /// converters (<c>new JsonSerializerOptions(JsonSerializerOptions.Web) { Converters = { ... } }</c>).
    /// </summary>
    /// <typeparam name="T">The item type.</typeparam>
    /// <param name="response">The response of a list or <c>QUERY</c> endpoint.</param>
    /// <param name="options">The JSON options the app writes with.</param>
    /// <param name="cancellationToken">Cancels reading.</param>
    /// <returns>The page: items, page, page size, total items, total pages.</returns>
    [SuppressMessage(
        "ApiDesign",
        "RS0026",
        Justification = "Mirrors ReadFromJsonAsync (with and without options); both overloads ship together, so no "
            + "binary break.")]
    public static async Task<PagedResult<T>> ReadPageAsync<T>(
        this HttpResponseMessage response, JsonSerializerOptions options, CancellationToken cancellationToken = default)
    {
        await response.AssertStatusAsync(HttpStatusCode.OK).ConfigureAwait(false);
        return await response.Content.ReadFromJsonAsync<PagedResult<T>>(options, cancellationToken).ConfigureAwait(
            false)
            ?? throw Failure("The page body is empty.");
    }

    private static Xunit.Sdk.XunitException Failure(string message) => new(message);
}
