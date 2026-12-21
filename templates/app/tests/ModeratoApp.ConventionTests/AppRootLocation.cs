using System.Reflection;

namespace ModeratoApp.ConventionTests;

/// <summary>
/// The app root (where <c>languages.json</c> and <c>compose</c> live) as the build recorded it in this assembly's
/// metadata: the test output can sit outside the checkout (the devcontainer's artifacts folder), so it cannot be found
/// by walking up from the output.
/// </summary>
internal static class AppRootLocation
{
    public static string AppRoot() =>
        Path.GetFullPath(
            typeof(AppRootLocation).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(
                metadata => metadata.Key == "AppRoot").Value!);
}
