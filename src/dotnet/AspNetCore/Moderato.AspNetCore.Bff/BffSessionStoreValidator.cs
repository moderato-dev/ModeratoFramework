using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.Bff;

internal sealed class InMemorySessionCache
{
    private readonly MemoryDistributedCache _cache = new(Options.Create(new MemoryDistributedCacheOptions()));

    public IDistributedCache Cache => _cache;
}

// ADR-0047: sessions live in a shared store; only Development and Testing fall back to memory.
internal sealed class BffSessionStoreValidator(
    IServiceProvider services,
    IHostEnvironment environment
) : IValidateOptions<BffOptions>
{
    public ValidateOptionsResult Validate(string? name, BffOptions options)
    {
        if (services.GetKeyedService<IDistributedCache>(BffDefaults.SessionStoreKey) is not null
            || environment.IsDevelopment()
            || string.Equals(environment.EnvironmentName, "Testing", StringComparison.OrdinalIgnoreCase))
            return ValidateOptionsResult.Success;

        return ValidateOptionsResult.Fail(
            $"{BffDefaults.SectionName}: no session store. In {environment.EnvironmentName} the sessions need a shared "
            + "keyed IDistributedCache "
            + "(key BffDefaults.SessionStoreKey): AddModeratoBffSqlServerSessionStore(\"Default\") from "
                + "Moderato.AspNetCore.Bff.SqlServer, or your own. "
            + "An in-memory session store is only for Development and Testing.");
    }
}
