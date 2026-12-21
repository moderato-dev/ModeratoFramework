using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.Bff;

/// <summary>
/// The in-memory distributed cache that stores sessions in Development and Testing when no keyed cache is registered.
/// </summary>
internal sealed class InMemorySessionCache
{
    private readonly MemoryDistributedCache _cache = new(Options.Create(new MemoryDistributedCacheOptions()));

    public IDistributedCache Cache => _cache;
}

/// <summary>
/// Sessions live in a shared store: without a keyed cache only Development and Testing fall back to memory (ADR-0047).
/// </summary>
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
