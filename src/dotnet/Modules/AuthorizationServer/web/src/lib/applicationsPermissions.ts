/** `AuthorizationServerPermissions` of `Moderato.Modules.AuthorizationServer`. */
export const applicationsPermissions = {
  read: 'authorization-server.connections.read',
  end: 'authorization-server.connections.end',
  readPlatform: 'authorization-server.connections.read-platform',
  endPlatform: 'authorization-server.connections.end-platform',
  settingsTenant: 'authorization-server.settings.manage-tenant',
  settingsPlatform: 'authorization-server.settings.manage-platform',
} as const;
