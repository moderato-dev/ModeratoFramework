using Moderato.Contracts;

namespace Moderato.Settings.Abstractions;

/// <summary>What an API returns of a <see cref="SettingState{TValue}"/>.</summary>
public static class SettingStateExtensions
{
    /// <summary>Who set the value and who locked it for this scope, for the response of a settings screen.</summary>
    /// <param name="state">What <see cref="ISettingInspector"/> gave.</param>
    public static SettingOrigin ToOrigin<TValue>(this SettingState<TValue> state)
    {
        ArgumentNullException.ThrowIfNull(state);

        return new SettingOrigin
        {
            SetIn = SourceOf(state.SetIn),
            LockedBy = state is { IsLocked: true, LockedBy: { } lockedBy } ? SourceOf(lockedBy) : null,
        };
    }

    private static SettingSource SourceOf(SettingLayer layer) => layer switch
    {
        SettingLayer.Code or SettingLayer.Configuration => SettingSource.App,
        SettingLayer.Platform => SettingSource.Platform,
        SettingLayer.Tenant => SettingSource.Tenant,
        _ => throw new ArgumentOutOfRangeException(nameof(layer), layer, "No screen for this layer yet."),
    };
}
