namespace Moderato.Authorization;

/// <summary>On a use case (its handler) that only a person does, in the app itself: a refund, deleting an account. No
/// tool for AI clients reaches it, and no endpoint with it takes an access token. The app decides which use cases are
/// critical; the framework marks none.</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class OnlyInAppAttribute : Attribute;
