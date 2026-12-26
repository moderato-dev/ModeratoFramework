import { useTranslation } from '@moderato-dev/i18n';
import { Badge, Button, Checkbox, Form, Stack, Text } from '@moderato-dev/ui-contracts/components';
import { useState } from 'react';
import type { SignInStepProps } from '../step.js';
import { ApplicationCard } from './ApplicationCard.js';
import type { ConsentQuestion } from './questions.js';

/** An application asks for access: the user chooses what it may do, or refuses. */
export function ConsentStep({ state, isPending, onComplete }: SignInStepProps) {
  const { t } = useTranslation('account');
  const { groups, canChooseTenant, ...who } = state.data as ConsentQuestion;
  const [refused, setRefused] = useState<readonly string[]>(() =>
    groups.filter(({ isSelected }) => !isSelected).map(({ name }) => name),
  );
  return (
    <Form
      aria-label={t('consent.title')}
      onSubmit={() => {
        onComplete({
          groups: groups.map(({ name }) => name).filter((name) => !refused.includes(name)),
        });
      }}
    >
      <ApplicationCard {...who} />
      <Text>{t(groups.length > 0 ? 'consent.choose' : 'consent.nothing')}</Text>
      {groups.map(({ name, title, description, isNew }) => (
        <Stack key={name} direction="row" gap="sm" align="center" wrap>
          <Checkbox
            name="groups"
            testId={`group-${name}`}
            label={title}
            description={description ?? undefined}
            isSelected={!refused.includes(name)}
            onChange={(isSelected) => {
              setRefused((current) =>
                isSelected ? current.filter((other) => other !== name) : [...current, name],
              );
            }}
          />
          {isNew && (
            <Badge tone="info" testId={`new-${name}`}>
              {t('consent.new')}
            </Badge>
          )}
        </Stack>
      ))}
      {groups.length > 0 && <Text tone="muted">{t('consent.limit')}</Text>}
      <Stack direction="row" gap="sm" wrap>
        <Button type="submit" variant="primary" testId="consent-allow" isPending={isPending}>
          {t('consent.allow')}
        </Button>
        <Button
          testId="consent-refuse"
          onPress={() => {
            onComplete({ isRefused: true });
          }}
        >
          {t('consent.refuse')}
        </Button>
      </Stack>
      {canChooseTenant && (
        <Button
          variant="ghost"
          testId="other-tenant"
          onPress={() => {
            onComplete({ isOtherTenant: true });
          }}
        >
          {t('consent.otherTenant')}
        </Button>
      )}
    </Form>
  );
}
