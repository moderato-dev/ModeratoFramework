import { PageHeader, SectionLayout, Stack, Text } from '@moderato-dev/ui-contracts/components';
import { useParams } from '@tanstack/react-router';
import { useShell } from '../context.js';
import { isGranted } from '../routing.js';
import { usePermissions } from '../use-auth.js';
import { OpenSection } from './open-section.js';
import type { SettingsPlace } from './settings-section.js';

/** The list of sections and the open one. */
export function SettingsPage({ place }: { place: SettingsPlace }) {
  const { messages, labelOf } = useShell();
  const granted = usePermissions();
  const { section: openId } = useParams({
    strict: false,
    select: (params: { section?: string }) => params,
  });
  const title = messages.settings[place.title];
  const items = place.sections
    .filter(({ permission }) => isGranted(permission, granted))
    .map(({ id, description, ...label }) => ({
      id,
      label: labelOf(label),
      to: `${place.to}/${id}`,
      ...(description
        ? {
            description: labelOf({
              ...description,
              ...(label.namespace ? { namespace: label.namespace } : {}),
            }),
          }
        : {}),
    }));

  return (
    <Stack gap="none">
      <PageHeader title={title} />
      <SectionLayout
        label={title}
        items={items}
        currentId={openId}
        listTo={place.to}
        testId="settings"
      >
        {openId === undefined ? (
          <Text tone="muted">{messages.settings.choose}</Text>
        ) : (
          <OpenSection key={openId} section={place.sections.find(({ id }) => id === openId)} />
        )}
      </SectionLayout>
    </Stack>
  );
}
