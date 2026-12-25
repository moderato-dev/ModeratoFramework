using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace Moderato.Modules.AuthorizationServer.Tests;

internal static class NotInUtc
{
    // CI runs in UTC, which hides a stored UTC time that is read as local time. Windows ignores TZ.
    [ModuleInitializer]
    [SuppressMessage("Usage", "CA2255", Justification = "Before the first test of this project.")]
    internal static void Use()
    {
        Environment.SetEnvironmentVariable("TZ", "Asia/Tokyo");
        TimeZoneInfo.ClearCachedData();
    }
}
