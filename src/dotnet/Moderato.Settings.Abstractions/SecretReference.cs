namespace Moderato.Settings.Abstractions;

/// <summary>The type of a secret setting: names the secret, never holds its value. Declare the property nullable
/// (<c>public SecretReference? ApiKey { get; set; }</c>; <see langword="null"/> = not set) and read the value with
/// <see cref="ISecretReader"/>.</summary>
/// <param name="Name">The name in the secret store: the layer, the tenant and the key of the setting.</param>
/// <param name="Version">Another one after every change by an admin.</param>
public sealed record SecretReference(string Name, string Version);
