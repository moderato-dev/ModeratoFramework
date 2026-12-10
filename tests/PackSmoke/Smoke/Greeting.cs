namespace Smoke;

/// <summary>Minimal type: the consumer must compile under the SDK's strict settings.</summary>
/// <param name="Text">The greeting.</param>
public sealed record Greeting(string Text);
