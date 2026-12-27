using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Identity;
using Ticketing.Host.Roles;

namespace Ticketing.Host.Seeding;

// The first platform administrator: a stored user without a tenant, there before the first sign-in.
public static class PlatformAdmin
{
    // A persona of personas.json without a tenant.
    private const string Subject = "petra";
    private const string Name = "Petra Platform";

    public static async Task CreateAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);
        await using var scope = services.CreateAsyncScope();
        var issuer = scope.ServiceProvider.GetRequiredService<IOptions<BffOptions>>().Value.Authority?.TrimEnd('/');
        var login = new UserLoginInfo($"{BffDefaults.OpenIdConnectScheme}|{issuer}", Subject, Name);
        var users = scope.ServiceProvider.GetRequiredService<IAppUserStore>();
        var id = AppUserId.New(scope.ServiceProvider.GetRequiredService<TimeProvider>());
        var admin = new AppUser(id, Name) { Roles = [PlatformRole.Name] };
        if (await users.CreateAsync(admin, login, cancellationToken))
            return;

        var existing = await users.FindByLoginAsync(login.LoginProvider, login.ProviderKey, cancellationToken);
        await users.SetRolesAsync(existing!.Id, [PlatformRole.Name], cancellationToken);
    }
}
