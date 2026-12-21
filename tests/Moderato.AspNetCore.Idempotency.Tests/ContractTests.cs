using Microsoft.Extensions.Time.Testing;
using Moderato.AspNetCore.Idempotency.Contract;
using Moderato.Idempotency.Abstractions;

namespace Moderato.AspNetCore.Idempotency.Tests;

/// <summary>
/// The in-memory store passes the store contract (not the transactional part: memory has no transactions).
/// </summary>
public sealed class AnInMemoryIdempotencyStore : IdempotencyStoreContract
{
    protected override Task<IIdempotencyStoreFixture> CreateFixtureAsync(FakeTimeProvider time) =>
        Task.FromResult<IIdempotencyStoreFixture>(new Fixture(new InMemoryIdempotencyStore(time)));

    // One shared store: memory has no units of work, every "scope" sees every claim at once.
    private sealed class Fixture(
        InMemoryIdempotencyStore store
    ) : IIdempotencyStoreFixture
    {
        public IIdempotencyStore OpenStore() => store;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
