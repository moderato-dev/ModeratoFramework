using Moderato.Files.Tests.Fixtures;

namespace Moderato.Files.Tests;

public sealed class BuildingAPath
{
    private const string FileId = "0193f000-0000-7000-8000-000000000001";

    [Fact]
    public void Is_tenant_folder_and_file_id()
    {
        using var host = new ShopHost();

        var path = host.InScopeOf<IFileStorage>(ShopHost.Acme).CreatePath("floorplans", Guid.Parse(FileId));

        Assert.Equal($"{TestTenants.Acme}/floorplans/{FileId}", path.ToString());
    }

    [Fact]
    public void Has_no_tenant_in_an_app_without_tenants()
    {
        using var host = new ShopHost(hasTenants: false);

        var path = host.InScopeOf<IFileStorage>(null).CreatePath("floorplans", Guid.Parse(FileId));

        Assert.Equal($"floorplans/{FileId}", path.ToString());
    }

    [Theory]
    [InlineData($"{TestTenants.Acme}/floorplans/{FileId}")]
    [InlineData($"floorplans/{FileId}")]
    public void Reads_back_from_the_text_in_the_file_record(string text) =>
        Assert.Equal(text, FilePath.Parse(text, null).ToString());

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(FileId)]
    [InlineData($"../{FileId}")]
    [InlineData($"acme/floorplans/{FileId}")]
    [InlineData($"/floorplans/{FileId}")]
    [InlineData($"{TestTenants.Acme}/{FileId}")]
    [InlineData($"{TestTenants.Acme}/../{FileId}")]
    [InlineData($"{TestTenants.Acme}/floorplans/plan.pdf")]
    [InlineData($"{TestTenants.Acme}/events/floorplans/{FileId}")]
    [InlineData("floorplans/00000000-0000-0000-0000-000000000000")]
    public void Refuses_any_other_text(string? text) => Assert.False(FilePath.TryParse(text, null, out _));

    [Theory]
    [InlineData("..")]
    [InlineData("Floorplans")]
    [InlineData("events/floorplans")]
    [InlineData("")]
    [InlineData(TestTenants.Globex)]
    public void Refuses_a_folder_that_could_change_the_path(string folder)
    {
        using var host = new ShopHost();
        var storage = host.InScopeOf<IFileStorage>(ShopHost.Acme);

        Assert.Throws<ArgumentException>(() => storage.CreatePath(folder, Guid.Parse(FileId)));
    }
}
