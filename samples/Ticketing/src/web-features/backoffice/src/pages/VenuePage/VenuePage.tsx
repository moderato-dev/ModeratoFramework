import { useTranslation } from '@moderato-dev/i18n';
import { appFetch } from '@moderato-dev/shell';
import { PageHeader, Spinner, Text } from '@moderato-dev/ui-contracts/components';
import { useQuery } from '@tanstack/react-query';
import { VenueForm, type CurrentVenue } from './VenueForm.js';

// `GET /api/moderato/units/current`: the units of the address, highest first; a venue is the only (and lowest) level.
interface CurrentUnits {
  levels: readonly (CurrentVenue & { unitType: string })[];
}

/** The settings of the venue the address names. Outside a venue it says where to pick one. */
export function VenuePage() {
  const { t } = useTranslation('backoffice');
  const { data, isPending } = useQuery({
    queryKey: ['moderato', 'units', 'current'],
    queryFn: ({ signal }) => appFetch<CurrentUnits>('/api/moderato/units/current', { signal }),
  });
  const venue = data?.levels.find(({ unitType }) => unitType === 'venue');

  return (
    <>
      <PageHeader title={t('venue.title')} description={t('venue.description')} />
      {isPending ? (
        <Spinner label={t('settings.loading')} />
      ) : venue ? (
        <VenueForm key={venue.id} venue={venue} />
      ) : (
        <Text tone="muted" testId="venue-none">
          {t('venue.none')}
        </Text>
      )}
    </>
  );
}
