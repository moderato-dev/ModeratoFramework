import { useTranslation } from '@moderato-dev/i18n';
import { Checkbox, Stack, Text } from '@moderato-dev/ui-contracts/components';
import type { AssignableRoleItem } from '../../api/generated/identity/index.js';

interface RoleCheckboxesProps {
  roles: readonly AssignableRoleItem[];
  field: {
    name: string;
    value: string[];
    onChange: (roles: string[]) => void;
    onBlur: () => void;
    error: string | undefined;
  };
}

/** Every box needs its own id for its label: the first keeps the field name (the error summary links to it). Empty when the administrator can give no role: the roles come from the provider, or they may only invite. */
export function RoleCheckboxes({ roles, field }: RoleCheckboxesProps) {
  const { t } = useTranslation('identity');
  if (roles.length === 0) {
    return null;
  }
  return (
    <Stack gap="sm">
      <Text>{t('invitations.roles')}</Text>
      {roles.map(({ role, name }, index) => (
        <Checkbox
          key={role}
          name={index === 0 ? field.name : `${field.name}-${role}`}
          label={name}
          testId={`invite-role-${role}`}
          isSelected={field.value.includes(role)}
          onChange={(isSelected) => {
            field.onChange(
              isSelected ? [...field.value, role] : field.value.filter((item) => item !== role),
            );
          }}
          onBlur={field.onBlur}
          error={index === roles.length - 1 ? field.error : undefined}
        />
      ))}
    </Stack>
  );
}
