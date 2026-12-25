/** `IdentityPermissions` of `Moderato.Modules.Identity.Contracts`, as far as the role screens ask for them. */
export const rolesPermissions = {
  read: 'identity.roles.read',
  create: 'identity.roles.create',
  copy: 'identity.roles.copy',
  edit: 'identity.roles.edit',
  delete: 'identity.roles.delete',
  disable: 'identity.roles.disable',
  enable: 'identity.roles.enable',
  setDefault: 'identity.roles.set-default',
} as const;
