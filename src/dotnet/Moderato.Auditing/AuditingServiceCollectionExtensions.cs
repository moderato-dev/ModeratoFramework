using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;
using Moderato.Context;

namespace Moderato.Auditing;

/// <summary>Registers auditing.</summary>
public static class AuditingServiceCollectionExtensions
{
    /// <summary>
    /// Adds the ambient audit scope (<see cref="IAuditContext"/>, <see cref="IAuditScopeFactory"/>, singleton), the
    /// <see cref="IAuditPolicy"/> and the audit scope carrier after the context propagation. Uses the registered
    /// <see cref="TimeProvider"/> (<see cref="TimeProvider.System"/> if none). Call once, in the host.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <returns>The same services, for chaining.</returns>
    public static IServiceCollection AddModeratoAuditing(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddModeratoContext();
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton(provider => new AmbientAuditScopes(provider.GetRequiredService<TimeProvider>()));
        services.TryAddSingleton<IAuditContext>(provider => provider.GetRequiredService<AmbientAuditScopes>());
        services.TryAddSingleton<IAuditScopeFactory>(provider => provider.GetRequiredService<AmbientAuditScopes>());
        services.TryAddSingleton<IAuditPolicy>(provider => new AuditPolicy(provider.GetServices<AuditModulePolicy>()));
        return services.AddContextCarrier(
            provider => new AuditScopeContextCarrier(provider.GetRequiredService<AmbientAuditScopes>()));
    }

    /// <summary>
    /// Configures what a module audits, explicitly, in the module's <c>Install</c>. Entity types and fields use keys
    /// (<c>account</c>, <c>iban</c>). A module configured twice is an <see cref="InvalidOperationException"/>.
    /// Modules without a policy are audited at <see cref="AuditLevel.Basic"/>.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <param name="moduleName">The module name (<c>banking</c>).</param>
    /// <param name="level">The level of the module's entity types that are not configured.</param>
    /// <param name="configure">Configures entity types and fields, or <see langword="null"/>.</param>
    /// <returns>The same services, for chaining.</returns>
    public static IServiceCollection AddAuditPolicy(
        this IServiceCollection services,
        string moduleName,
        AuditLevel level,
        Action<AuditModuleBuilder>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(moduleName);

        if (services.Any(d => d.ImplementationInstance is AuditModulePolicy policy
                && string.Equals(policy.ModuleName, moduleName, StringComparison.Ordinal)))
        {
            throw new InvalidOperationException($"The audit policy of module '{moduleName}' is configured twice.");
        }

        var builder = new AuditModuleBuilder();
        configure?.Invoke(builder);
        return services.AddSingleton(new AuditModulePolicy(moduleName, level, builder));
    }
}
