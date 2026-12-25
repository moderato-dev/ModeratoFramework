namespace Moderato.Files;

/// <summary>Who creates the containers. The host chooses, there is no default.</summary>
public enum ContainerCreation
{
    /// <summary>The infrastructure creates them; the app does not start when one is missing.</summary>
    Check,

    /// <summary>The app creates what is missing at start; it needs the right to create storage.</summary>
    Create,
}
