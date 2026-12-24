using System.Reflection;
using System.Reflection.Emit;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.ServiceDefaults.Tests;

public sealed class WarningAboutAPackageWithoutItsLine
{
    private const string Line = "builder.AddModeratoImpersonation()";

    [Fact]
    public async Task A_marked_package_without_its_line_gives_one_warning_that_names_the_package_and_the_line()
    {
        var package = Package("Moderato.Impersonation", Line);

        await using var host = await TestHost.StartAsync(build: builder => InTheApp(builder, package));

        var warning = Assert.Single(host.Logs.Messages, IsWarning);
        Assert.Contains("Moderato.Impersonation", warning, StringComparison.Ordinal);
        Assert.Contains(Line, warning, StringComparison.Ordinal);
        Assert.Contains("remove the package", warning, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("service")]
    [InlineData("keyed service")]
    [InlineData("instance")]
    [InlineData("options")]
    public async Task A_marked_package_whose_line_registered_one_of_its_types_gives_no_warning(string registration)
    {
        var package = Package("Moderato.Impersonation", Line);
        var service = package.GetType("Impersonation", throwOnError: true)!;

        await using var host = await TestHost.StartAsync(build: builder =>
        {
            InTheApp(builder, package);
            builder.Services.Add(registration switch
            {
                "service" => ServiceDescriptor.Describe(service, service, ServiceLifetime.Singleton),
                "keyed service" => ServiceDescriptor.DescribeKeyed(
                    typeof(object),
                    "impersonation",
                    service,
                    ServiceLifetime.Singleton),
                "instance" => new ServiceDescriptor(typeof(object), Activator.CreateInstance(service)!),
                _ => ServiceDescriptor.Describe(
                    typeof(List<>).MakeGenericType(service),
                    _ => new object(),
                    ServiceLifetime.Singleton),
            });
        });

        Assert.DoesNotContain(host.Logs.Messages, IsWarning);
    }

    [Fact]
    public async Task Only_the_package_without_its_line_is_named()
    {
        var added = Package("Moderato.PersonalKeys", "builder.AddModeratoPersonalKeys()");
        var forgotten = Package("Moderato.Impersonation", Line);

        await using var host = await TestHost.StartAsync(build: builder =>
        {
            InTheApp(builder, added, forgotten);
            builder.Services.AddSingleton(added.GetType("Impersonation", throwOnError: true)!);
        });

        var warning = Assert.Single(host.Logs.Messages, IsWarning);
        Assert.StartsWith("Moderato.Impersonation ", warning, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_app_without_marked_packages_logs_nothing_extra()
    {
        await using var host = await TestHost.StartAsync();

        Assert.DoesNotContain(host.Logs.Messages, IsWarning);
    }

    [Fact]
    public void Every_framework_package_in_the_app_is_looked_at_also_one_no_code_uses()
    {
        var inTheOutput = Directory.GetFiles(AppContext.BaseDirectory, "Moderato.*.dll")
            .Select(Path.GetFileNameWithoutExtension)
            .Order(StringComparer.Ordinal);

        var lookedAt = OptInPackages.FrameworkAssembliesInTheApp()
            .Select(assembly => assembly.GetName().Name)
            .Order(StringComparer.Ordinal);

        Assert.Equal(inTheOutput, lookedAt);
    }

    private static bool IsWarning(string message) => message.Contains("ADR-0063", StringComparison.Ordinal);

    private static void InTheApp(WebApplicationBuilder builder, params Assembly[] packages) =>
        builder.Services.AddSingleton(new OptInPackages(packages));

    // What <AssemblyMetadata Include="Moderato:OpensDoor" Value="…" /> in a package's csproj compiles to.
    private static Assembly Package(string name, string line)
    {
        var metadata = typeof(AssemblyMetadataAttribute).GetConstructor([typeof(string), typeof(string)])!;
        var assembly = AssemblyBuilder.DefineDynamicAssembly(
            new AssemblyName(name),
            AssemblyBuilderAccess.Run,
            [new CustomAttributeBuilder(metadata, ["Moderato:OpensDoor", line])]);
        var type = assembly.DefineDynamicModule(name).DefineType("Impersonation", TypeAttributes.Public).CreateType();
        return type.Assembly;
    }
}
