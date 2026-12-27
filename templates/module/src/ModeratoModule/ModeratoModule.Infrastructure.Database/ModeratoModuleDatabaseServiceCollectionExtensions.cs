using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.EntityFrameworkCore;
using Moderato.Idempotency.EntityFrameworkCore;
//#if (!singleTenant)
using Moderato.MultiTenancy.EntityFrameworkCore;
//#endif
using ModeratoModule.Domain.Shared;

namespace ModeratoModule.Infrastructure.Database;

public static class ModeratoModuleDatabaseServiceCollectionExtensions
{
    public static IServiceCollection AddModeratoModuleDatabase(
        this IServiceCollection services,
        IConfiguration configuration)
    {
//#if (singleTenant)
        services.AddModuleDbContext<ModeratoModuleDbContext>(configuration, ModeratoModuleNames.Module);
//#else
        services.AddModuleDbContext<ModeratoModuleDbContext>(
            configuration,
            ModeratoModuleNames.Module,
            options => options.UseTenantIsolation());
//#endif
        services.AddEntityFrameworkIdempotency<ModeratoModuleDbContext>(ModeratoModuleNames.Module);
        return services;
    }
}
