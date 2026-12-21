namespace ModeratoModule.Application.Contracts;

/// <summary>
/// The module's permissions: each is an authorization policy of the same name (<c>AddPermissions</c>) and a
/// <c>permission</c>
/// claim value, <c>&lt;module&gt;.&lt;area&gt;.&lt;action&gt;</c>. Flat constants: nested public types trip CA1034.
/// </summary>
public static class ModeratoModulePermissions
{
    /// <summary>
    /// Every permission of the module, for <c>AddPermissions</c>: add each new constant here, one per line.
    /// </summary>
    public static IReadOnlyList<string> All { get; } =
        [
        ];
}
