using Microsoft.AspNetCore.Mvc.Testing;

namespace Moderato.Testing.Integration;

/// <summary>Clients signed in through the test scheme (<see cref="TestAuthentication"/>), or anonymous.</summary>
public static class TestClientExtensions
{
    /// <summary>Creates a client signed in as the user built from <see cref="TestUser.Default"/>.</summary>
    /// <typeparam name="TEntryPoint">The app's entry point.</typeparam>
    /// <param name="factory">A factory with the test scheme, e.g.
    /// <see cref="ModeratoWebApplicationFactory{TEntryPoint}"/>.</param>
    /// <param name="user">Describes the user: <c>user =>
    /// user.WithId("u1").InTenant("acme").WithPermissions("accounts.open")</c>.</param>
    /// <returns>The client; dispose it.</returns>
    public static HttpClient CreateClientAs<TEntryPoint>(
        this WebApplicationFactory<TEntryPoint> factory,
        Func<TestUser, TestUser> user)
        where TEntryPoint : class
    {
        ArgumentNullException.ThrowIfNull(user);
        return factory.CreateClientAs(user(TestUser.Default));
    }

    /// <summary>Creates a client signed in as <paramref name="user"/>.</summary>
    /// <typeparam name="TEntryPoint">The app's entry point.</typeparam>
    /// <param name="factory">A factory with the test scheme, e.g.
    /// <see cref="ModeratoWebApplicationFactory{TEntryPoint}"/>.</param>
    /// <param name="user">The user.</param>
    /// <returns>The client; dispose it.</returns>
    public static HttpClient CreateClientAs<TEntryPoint>(this WebApplicationFactory<TEntryPoint> factory, TestUser user)
        where TEntryPoint : class
    {
        ArgumentNullException.ThrowIfNull(factory);
        ArgumentNullException.ThrowIfNull(user);
        var client = factory.CreateClient();
        user.ApplyTo(client);
        return client;
    }

    /// <summary>Creates a client without a user: protected endpoints answer 401.</summary>
    /// <typeparam name="TEntryPoint">The app's entry point.</typeparam>
    /// <param name="factory">The factory.</param>
    /// <returns>The client; dispose it.</returns>
    public static HttpClient CreateAnonymousClient<TEntryPoint>(this WebApplicationFactory<TEntryPoint> factory)
        where TEntryPoint : class
    {
        ArgumentNullException.ThrowIfNull(factory);
        return factory.CreateClient();
    }
}
