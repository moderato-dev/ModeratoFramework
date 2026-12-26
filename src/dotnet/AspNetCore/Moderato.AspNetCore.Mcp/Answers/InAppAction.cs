using System.ComponentModel;

namespace Moderato.AspNetCore.Mcp;

/// <summary>The answer of a tool for something only a person does, in the app; made by
/// <see cref="AppLinks.DoInAppAsync"/>.</summary>
public sealed record InAppAction
{
    /// <summary>Always false: nothing happened yet.</summary>
    [Description("False: nothing happened yet.")]
    public bool IsDone { get; init; }

    /// <summary>That an AI cannot do this and what it can do, in the language of the call.</summary>
    [Description("What you can do with this answer.")]
    public required string Message { get; init; }

    /// <summary>What the user does on the page.</summary>
    [Description("What the user does on the page.")]
    public required string Instruction { get; init; }

    /// <summary>The page, in the tenant and unit of the call.</summary>
    [Description("The page in the app.")]
    public required Uri Link { get; init; }

    /// <summary>The name of the tenant, so the user can check it.</summary>
    [Description("The organisation the page belongs to.")]
    public string? Tenant { get; init; }

    /// <summary>The name of the unit, below the units above it.</summary>
    [Description("The part of the organisation the page belongs to.")]
    public string? Unit { get; init; }
}
