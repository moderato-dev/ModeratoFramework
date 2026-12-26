using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moderato.AspNetCore.Endpoints;
using Moderato.Settings;
using Moderato.Settings.Abstractions;

namespace Moderato.AspNetCore.Bff;

/// <summary>Registers what a sign-in must have been for a role or a permission.</summary>
public static class SignInRequirementsHostApplicationBuilderExtensions
{
    /// <summary>A stronger or more recent sign-in for some roles or permissions; for a part of the app or an action:
    /// <c>RequireSignIn</c> on its endpoints. This is the minimum of the app: a tenant can only ask more.</summary>
    /// <param name="builder">The host builder, after <c>AddModeratoBff</c>.</param>
    /// <param name="configure">The requirements.</param>
    public static IHostApplicationBuilder AddModeratoSignInRequirements(
        this IHostApplicationBuilder builder,
        Action<SignInRequirementsBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configure);
        configure(new SignInRequirementsBuilder(builder.Services));
        return builder;
    }
}

/// <summary>The sign-in requirements of the app. Several for one user: all must be met.</summary>
public sealed class SignInRequirementsBuilder
{
    private readonly IServiceCollection _services;

    internal SignInRequirementsBuilder(IServiceCollection services) => _services = services;

    /// <summary>Everything a user with this role does needs such a sign-in, also when the role is on one unit
    /// only.</summary>
    /// <param name="role">The name of the role.</param>
    /// <param name="requirement">What the sign-in must have been.</param>
    public SignInRequirementsBuilder ForRole(string role, SignInRequirement requirement)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(role);
        ArgumentNullException.ThrowIfNull(requirement);
        _services.Configure<SignInRequirementOptions>(options => options.Roles.Add((role, requirement)));
        return this;
    }

    /// <summary>The endpoints with this permission need such a sign-in; the rest of the app does not. A permission that
    /// only a handler checks is not seen: put <c>RequireSignIn</c> on that endpoint.</summary>
    /// <param name="permission">The permission.</param>
    /// <param name="requirement">What the sign-in must have been.</param>
    public SignInRequirementsBuilder ForPermission(string permission, SignInRequirement requirement)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(permission);
        ArgumentNullException.ThrowIfNull(requirement);
        _services.Configure<SignInRequirementOptions>(options => options.Permissions.Add((permission, requirement)));
        return this;
    }

    /// <summary>A tenant administrator can ask a second step for more roles (<see cref="SignInRequirementSettings"/>);
    /// the identity module has the endpoints and the screen. In an app without tenants: its administrator.</summary>
    public SignInRequirementsBuilder LetTenantsRequireMore()
    {
        _services.Configure<SignInRequirementOptions>(options => options.CanTenantsRequireMore = true);
        _services.AddSettings<SignInRequirementSettings>(SignInRequirementSettings.Section, settings => settings
            .Setting(s => s.SecondStepRoles, SettingLayer.Platform, SettingLayer.Tenant)
            .ChangedWith(SettingLayer.Platform, BffPermissions.SettingsManagePlatform)
            .ChangedWith(SettingLayer.Tenant, BffPermissions.SettingsManageTenant));
        return this;
    }
}

/// <summary>What the platform and a tenant ask on top of the app (<c>Moderato:Bff:SignInRequirements</c>). Every level
/// adds to the one above: none takes a requirement away.</summary>
public sealed class SignInRequirementSettings
{
    /// <summary>The configuration section.</summary>
    public const string Section = $"{BffDefaults.SectionName}:SignInRequirements";

    /// <summary>The roles that need a second step.</summary>
    public IReadOnlyList<string> SecondStepRoles { get; set; } = [];
}

internal sealed class SignInRequirementOptions
{
    public List<(string Role, SignInRequirement Requirement)> Roles { get; } = [];

    public List<(string Permission, SignInRequirement Requirement)> Permissions { get; } = [];

    public bool CanTenantsRequireMore { get; set; }
}
