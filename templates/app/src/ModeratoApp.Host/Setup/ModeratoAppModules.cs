using Moderato.Modularity;

namespace ModeratoApp.Host.Setup;

// The app's own modules and what belongs to them only.
public static class ModeratoAppModules
{
    public static IHostApplicationBuilder AddModeratoAppModules(this IHostApplicationBuilder builder)
    {
        // Generated: every referenced module (AppModules.g.cs). A subset: paste the generated lines and delete the ones
        // this host does not run (the convention tests check every subscription and job still has a host).
        builder.AddReferencedModules();
        return builder;
    }
}
