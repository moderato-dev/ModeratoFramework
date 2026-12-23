using System.Reflection;

namespace Banking.ConventionTests;

internal static class AppRootLocation
{
    public static string AppRoot() =>
        Path.GetFullPath(
            typeof(AppRootLocation).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(
                metadata => metadata.Key == "AppRoot").Value!);
}
