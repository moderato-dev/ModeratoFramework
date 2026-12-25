/** `TenantsPermissions` of `Moderato.Modules.Tenants.Contracts`, as far as the screens ask for them. */
export const tenantsPermissions = {
  read: 'tenants.read',
  usersRead: 'tenants.users.read',
  usersDisable: 'tenants.users.disable',
  usersEnable: 'tenants.users.enable',
  profileRead: 'tenants.profile.read',
  profileEdit: 'tenants.profile.edit',
} as const;
