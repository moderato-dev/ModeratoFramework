namespace Moderato.Modules.AuthorizationServer;

/// <summary>Whether a user hears that a new application got access to their account.</summary>
public enum NewConnectionNotice
{
    /// <summary>No message.</summary>
    None,

    /// <summary>A notification (<see cref="ApplicationConnectedNotification"/>), queued with the connection. The host
    /// needs messaging and <c>AddModeratoNotifications()</c>, and a module that dispatches the notifications of
    /// <see cref="AuthorizationServerModule.ModuleName"/>.</summary>
    Notification,
}
