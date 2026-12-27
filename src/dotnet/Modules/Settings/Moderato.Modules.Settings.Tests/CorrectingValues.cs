using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing.Primitives;
using Moderato.Modules.Settings.Application;
using Moderato.Modules.Settings.Infrastructure.Database;
using Moderato.Modules.Settings.Migrations;
using Moderato.Modules.Settings.Tests.Fixtures;
using Moderato.Settings.Abstractions;

namespace Moderato.Modules.Settings.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class CorrectingValues(
    SettingsDatabase database
) : IClassFixture<SettingsDatabase>,
    IAsyncLifetime
{
    private const string MaxTickets = "Shop:Orders:MaxTickets";

    private ShopApp _app = null!;

    public async ValueTask InitializeAsync()
    {
        await database.ClearAsync();
        _app = await ShopApp.StartAsync(database.ConnectionString);
        await _app.ChangeAsync(null, change => change.Set(s => s.MaxTickets, 3));
        await _app.ChangeAsync(ShopApp.Acme, change => change.Set(s => s.MaxTickets, 8));
        await _app.ChangeAsync(ShopApp.Globex, change => change.Set(s => s.MaxTickets, 5));
        await database.ExecuteAsync("DELETE FROM settings.OutboxMessages;");
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_platform_sees_how_many_tenants_no_longer_fit_and_nothing_changes()
    {
        var one = await _app.CountTenantsToCorrectAsync(change => AtMost(change, 6));
        var both = await _app.CountTenantsToCorrectAsync(change => AtMost(change, 4));
        var none = await _app.CountTenantsToCorrectAsync(change => AtMost(change, 8));

        Assert.Equal((1, 2, 0), (one.Value, both.Value, none.Value));
        Assert.Equal(8, _app.MaxTickets(ShopApp.Acme));
    }

    [Fact]
    public async Task A_tighter_limit_is_refused_until_the_platform_picks_a_correction()
    {
        var result = await _app.TryChangeAsync(null, change => AtMost(change, 6));

        Assert.True(result.Error is SettingsErrors.CorrectionRequired { Tenants: 1 });
        Assert.Equal(8, _app.MaxTickets(ShopApp.Acme));
    }

    [Fact]
    public async Task Nearest_changes_only_the_values_that_do_not_fit_once_and_audited_for_their_tenant()
    {
        await _app.ChangeAsync(null, change => AtMost(change, 6).Correct(s => s.MaxTickets, SettingCorrection.Nearest));
        Assert.Equal(6, _app.MaxTickets(ShopApp.Acme));

        await _app.RunJobsAsync();
        await _app.RunJobsAsync();

        var record = Assert.Single(await CorrectionRecordsAsync());
        var change = Assert.Single(record.Changes);
        Assert.Equal(
            (AuditAction.Changed, "Tenant/" + MaxTickets, ShopApp.Acme.Value),
            (record.Action, record.EntityId, record.TenantId));
        Assert.Equal(
            (null, "system:job:settings.correct-values", "admin-1"),
            (record.UserId, record.SystemActor, record.TriggeredByUserId));
        Assert.Equal(("8", "6"), (change.OldValue?.Value as string, change.NewValue?.Value as string));
        await _app.ChangeAsync(null, limits => limits.RemoveLimit(s => s.MaxTickets));
        Assert.Equal((6, 5), (_app.MaxTickets(ShopApp.Acme), _app.MaxTickets(ShopApp.Globex)));
    }

    [Fact]
    public async Task A_lock_with_the_same_limit_needs_no_second_choice_while_the_job_has_not_run()
    {
        await _app.ChangeAsync(null, change => AtMost(change, 6).Correct(s => s.MaxTickets, SettingCorrection.Nearest));

        await _app.ChangeAsync(null, change => AtMost(change, 6).Lock(s => s.MaxTickets));
        await _app.ChangeAsync(null, change => AtMost(change, 6).Unlock(s => s.MaxTickets));
        var tighter = await _app.TryChangeAsync(null, change => AtMost(change, 4));
        await _app.RunJobsAsync();

        Assert.True(tighter.Error is SettingsErrors.CorrectionRequired { Tenants: 2 });
        Assert.Equal((6, 5), (_app.MaxTickets(ShopApp.Acme), _app.MaxTickets(ShopApp.Globex)));
    }

    [Fact]
    public async Task Reset_returns_the_values_that_do_not_fit_to_the_inherited_one()
    {
        await _app.ChangeAsync(null, change => AtMost(change, 6).Correct(s => s.MaxTickets, SettingCorrection.Reset));

        await _app.RunJobsAsync();

        Assert.Equal((3, 5), (_app.MaxTickets(ShopApp.Acme), _app.MaxTickets(ShopApp.Globex)));
        Assert.Equal(AuditAction.Deleted, Assert.Single(await CorrectionRecordsAsync()).Action);
    }

    [Theory]
    [InlineData(SettingCorrection.Nearest, SettingCorrection.Reset, 3)]
    [InlineData(SettingCorrection.Reset, SettingCorrection.Nearest, 4)]
    public async Task The_last_correction_chosen_before_the_job_runs_counts(
        SettingCorrection first,
        SettingCorrection last,
        int expected)
    {
        await _app.ChangeAsync(null, change => AtMost(change, 6).Correct(s => s.MaxTickets, first));
        _app.Time.Advance(TimeSpan.FromMinutes(1));
        await _app.ChangeAsync(null, change => AtMost(change, 4).Correct(s => s.MaxTickets, last));

        await _app.RunJobsAsync();
        await _app.ChangeAsync(null, limits => limits.RemoveLimit(s => s.MaxTickets));

        Assert.Equal(
            (expected, expected),
            (_app.MaxTickets(ShopApp.Acme), _app.MaxTickets(ShopApp.Globex)));
        Assert.Equal(0, await database.PendingCorrectionsAsync());
    }

    [Fact]
    public async Task A_correction_chosen_while_the_job_starts_is_not_lost()
    {
        var changes = new Queue<Func<Task>>([
            () => _app.ChangeAsync(
                null,
                change => AtMost(change, 6).Correct(s => s.MaxTickets, SettingCorrection.Nearest)),
        ]);
        await using var app = await ShopApp.StartAsync(
            database.ConnectionString,
            configure: services => services.AddScoped<ISettingCorrectionStore>(provider => new ChangedBeforeFind(
                new SettingCorrectionStore(
                    provider.GetRequiredService<SettingsDbContext>(),
                    provider.GetRequiredService<TimeProvider>()),
                changes)));

        await app.RunJobsAsync();
        await app.ChangeAsync(null, limits => limits.RemoveLimit(s => s.MaxTickets));

        Assert.Empty(changes);
        Assert.Equal(6, app.MaxTickets(ShopApp.Acme));
    }

    [Fact]
    public async Task A_value_that_fits_again_before_the_job_runs_is_kept()
    {
        await _app.ChangeAsync(null, change => AtMost(change, 6).Correct(s => s.MaxTickets, SettingCorrection.Nearest));
        await _app.ChangeAsync(null, change => change.RemoveLimit(s => s.MaxTickets));

        await _app.RunJobsAsync();

        Assert.Equal(8, _app.MaxTickets(ShopApp.Acme));
    }

    [Fact]
    public async Task A_correction_the_settings_class_refuses_leaves_the_tenant_a_value_that_works()
    {
        await _app.ChangeAsync(ShopApp.Acme, change => change.Set(s => s.MinTickets, 5));
        await _app.ChangeAsync(null, change => AtMost(change, 6).Correct(s => s.MaxTickets, SettingCorrection.Reset));

        await _app.RunJobsAsync();

        Assert.Equal(6, _app.MaxTickets(ShopApp.Acme));
    }

    [Fact]
    public async Task A_data_migration_corrects_every_layer_after_a_limit_got_tighter_in_code_once()
    {
        await _app.ChangeAsync(null, change => change.Set(s => s.MaxTickets, 7));
        Assert.True(Migrate("fewer tickets", SettingCorrection.Nearest));

        await _app.RunJobsAsync();

        Assert.Equal(
            (6, 6, 5),
            (_app.MaxTickets(), _app.MaxTickets(ShopApp.Acme), _app.MaxTickets(ShopApp.Globex)));

        await _app.ChangeAsync(ShopApp.Acme, change => change.Set(s => s.MaxTickets, 9));
        Assert.False(Migrate("fewer tickets", SettingCorrection.Nearest));
        await _app.RunJobsAsync();

        Assert.Equal(9, _app.MaxTickets(ShopApp.Acme));
    }

    [Fact]
    public async Task A_correction_of_a_setting_this_host_does_not_have_waits_for_another_host()
    {
        SettingsMigrations.CorrectValues(
            database.ConnectionString,
            "other module",
            "Other:Section:Setting",
            SettingLimit.AtMost(6),
            SettingCorrection.Reset);

        await _app.RunJobsAsync();

        Assert.Equal(1, await database.PendingCorrectionsAsync());
    }

    private static SettingChanges<ShopSettings> AtMost(SettingChanges<ShopSettings> change, int maximum) =>
        change.Limit(s => s.MaxTickets, SettingLimit.AtMost(maximum));

    private bool Migrate(string name, SettingCorrection correction) => SettingsMigrations.CorrectValues(
        database.ConnectionString,
        name,
        MaxTickets,
        SettingLimit.AtMost(6),
        correction);

    private async Task<List<AuditRecord>> CorrectionRecordsAsync() =>
        (await database.AuditRecordsAsync())
        .Where(record => record.EntityType == SettingsModule.AuditedEntityType)
        .ToList();

    private sealed class ChangedBeforeFind(
        ISettingCorrectionStore store,
        Queue<Func<Task>> changes
    ) : ISettingCorrectionStore
    {
        public async Task<IReadOnlyList<PendingCorrection>> FindPendingAsync(CancellationToken cancellationToken)
        {
            if (changes.TryDequeue(out var change))
                await change();

            return await store.FindPendingAsync(cancellationToken);
        }

        public Task CompleteAsync(string id, CancellationToken cancellationToken) =>
            store.CompleteAsync(id, cancellationToken);
    }
}
