using System.Linq.Expressions;

namespace Moderato.Settings.Abstractions;

/// <summary>Explains a setting for a screen: the layer its value comes from, its limits, who locked it. Scoped: the
/// tenant of the scope, else the platform. Code that only needs the value reads <c>IOptionsSnapshot&lt;T&gt;</c>.
/// </summary>
public interface ISettingInspector
{
    /// <summary>The state of one setting.</summary>
    /// <param name="setting">The property: <c>s =&gt; s.MaxTickets</c>.</param>
    SettingState<TValue> Inspect<TSettings, TValue>(Expression<Func<TSettings, TValue>> setting)
        where TSettings : class, new();
}
