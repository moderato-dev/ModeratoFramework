using Moderato.AspNetCore.OpenApi;
using Moderato.Modularity;
using Moderato.Modules.Audit;
#if (authLocal)
using Moderato.Modules.Identity;
#endif

namespace ModeratoApp.Host.Setup;

public static class ModeratoModules
{
    public static IHostApplicationBuilder AddModeratoModules(this IHostApplicationBuilder builder)
    {
        // The audit module records the changes of the app's modules; it refuses to run without one.
#if (authLocal)
        // The identity module adds the sign-ins; it is in the registry only when it manages users or roles.
        string[] audited =
        [
            .. builder.GetModuleRegistry().Modules
                .Select(module => module.Name)
                .Union([IdentityModule.ModuleName]),
        ];
#else
        string[] audited = [.. builder.GetModuleRegistry().Modules.Select(module => module.Name)];
#endif
        if (audited.Length > 0)
            builder.AddAuditModule(audit => audit
                .AuditedModules(audited)
                .UseSqlServerConnectionString(
                    HostSettings.AuditConnectionStringName,
                    fallbackName: HostSettings.DefaultConnectionStringName));

        // One OpenAPI document per module and a combined one (ADR-0031), so after the last module. AddOpenApi is called
        // here, in the host project: the native XML comment generator intercepts it.
        return builder.AddModeratoOpenApiDocuments(
            (name, configure) => builder.Services.AddOpenApi(name, configure));
    }
}
