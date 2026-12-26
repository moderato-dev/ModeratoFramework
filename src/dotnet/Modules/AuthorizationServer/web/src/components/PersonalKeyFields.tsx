import { useTranslation } from '@moderato-dev/i18n';
import { Checkbox, Stack, Text, TextField } from '@moderato-dev/ui-contracts/components';
import type { PersonalKeyOptionsResponse } from '../api/generated/authorization-server/index.js';

interface PersonalKeyFieldsProps {
  options: PersonalKeyOptionsResponse | undefined;
  name: string;
  onName: (name: string) => void;
  groups: ReadonlySet<string>;
  onGroups: (groups: ReadonlySet<string>) => void;
  units: ReadonlySet<string>;
  onUnits: (units: ReadonlySet<string>) => void;
}

const toggled = (set: ReadonlySet<string>, value: string, isOn: boolean) => {
  const next = new Set(set);
  if (isOn) {
    next.add(value);
  } else {
    next.delete(value);
  }
  return next;
};

/** The name, permission groups and units of a new key. */
export function PersonalKeyFields(props: PersonalKeyFieldsProps) {
  const { options, name, onName, groups, onGroups, units, onUnits } = props;
  const { t } = useTranslation('authorization-server');
  return (
    <>
      <TextField
        name="name"
        label={t('keys.name')}
        value={name}
        onChange={onName}
        isRequired
        testId="personal-key-name"
      />
      {(options?.permissionGroups ?? []).map((group) => (
        <Checkbox
          key={group}
          name={`group-${group}`}
          label={group}
          isSelected={groups.has(group)}
          onChange={(isOn) => {
            onGroups(toggled(groups, group, isOn));
          }}
          testId={`personal-key-group-${group}`}
        />
      ))}
      {(options?.units ?? []).length > 0 ? (
        <Stack gap="sm">
          <Text tone="muted">{t('keys.unitsHelp')}</Text>
          {(options?.units ?? []).map((unit) => (
            <Checkbox
              key={unit.unitId}
              name={`unit-${unit.unitId}`}
              label={unit.name}
              isSelected={units.has(unit.unitId)}
              onChange={(isOn) => {
                onUnits(toggled(units, unit.unitId, isOn));
              }}
              testId={`personal-key-unit-${unit.unitId}`}
            />
          ))}
        </Stack>
      ) : null}
    </>
  );
}
