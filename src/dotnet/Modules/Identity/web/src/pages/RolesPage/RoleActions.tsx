import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { FormProblem, usePermission } from '@moderato-dev/shell';
import { Button, Stack } from '@moderato-dev/ui-contracts/components';
import {
  deleteRole,
  disableRole,
  enableRole,
  identityQueries,
  makeRoleNotDefault,
  type RoleResponse,
} from '../../api/generated/identity/index.js';
import { rolesPermissions } from '../../lib/rolesPermissions.js';

type Change = 'disable' | 'enable' | 'delete' | 'notDefault';
const changes = {
  disable: disableRole,
  enable: enableRole,
  delete: deleteRole,
  notDefault: makeRoleNotDefault,
};

interface RoleActionsProps {
  role: RoleResponse;
  /** Without own roles a role cannot be copied: the app has fixed roles only. */
  hasOwnRoles: boolean;
  /** A dialog the table shows: it needs a decision first. */
  onDialog: (kind: 'copy' | 'default') => void;
}

/** What the signed-in user may do with a role; a fixed role can only be copied. */
export function RoleActions({ role, hasOwnRoles, onDialog }: RoleActionsProps) {
  const { t } = useTranslation('identity');
  const can = {
    copy: usePermission(rolesPermissions.copy),
    setDefault: usePermission(rolesPermissions.setDefault),
    disable: usePermission(rolesPermissions.disable),
    enable: usePermission(rolesPermissions.enable),
    delete: usePermission(rolesPermissions.delete),
  };
  const change = useApiMutation(
    ({ kind }: { kind: Change }, init) => changes[kind](role.role, init),
    {
      invalidates: [identityQueries.all()],
    },
  );
  const run = (kind: Change) => (
    <Button
      size="sm"
      variant={kind === 'delete' ? 'danger' : 'secondary'}
      testId={`${kind}-${role.role}`}
      aria-label={t(`roles.${kind}Named`, { name: role.name })}
      isDisabled={change.isPending}
      onPress={() => {
        change.mutate({ kind });
      }}
    >
      {t(`roles.${kind}`)}
    </Button>
  );
  const open = (kind: 'copy' | 'default', label: string, name: string) => (
    <Button
      size="sm"
      variant="secondary"
      testId={`${kind}-${role.role}`}
      aria-label={name}
      onPress={() => {
        onDialog(kind);
      }}
    >
      {label}
    </Button>
  );
  const switchOf = role.isDisabled
    ? can.enable
      ? run('enable')
      : null
    : can.disable
      ? run('disable')
      : null;
  return (
    <Stack gap="sm">
      <FormProblem error={change.error} testId={`role-problem-${role.role}`} />
      <Stack direction="row" gap="sm" wrap>
        {can.copy && hasOwnRoles
          ? open('copy', t('copy.action'), t('copy.title', { name: role.name }))
          : null}
        {role.isStatic ? null : (
          <>
            {can.setDefault && !role.isDefault
              ? open(
                  'default',
                  t('roles.makeDefault'),
                  t('roles.defaultNamed', { name: role.name }),
                )
              : null}
            {can.setDefault && role.isDefault ? run('notDefault') : null}
            {switchOf}
            {can.delete ? run('delete') : null}
          </>
        )}
      </Stack>
    </Stack>
  );
}
