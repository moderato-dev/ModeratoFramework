using Microsoft.Extensions.DependencyInjection;
using Moderato.Units.AspNetCore;

namespace Moderato.Modules.AuthorizationServer;

// A key limited to units is only safe where the unit check runs; that check exists when the app registered units.
internal static class PersonalKeyUnits
{
    public static bool AreRegistered(IServiceProvider services) =>
        services.GetService<IServiceProviderIsService>()?.IsService(typeof(UnitLinks)) == true;
}
