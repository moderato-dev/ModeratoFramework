import { useTranslation } from '@moderato-dev/i18n';
import { appFetch, useShell } from '@moderato-dev/shell';
import { Alert, PageHeader, Spinner } from '@moderato-dev/ui-contracts/components';
import { useQuery } from '@tanstack/react-query';
import { getVenueAccessQuery } from '@ticketing/api/catalog';
import { PickVenueList } from './PickVenueList.js';
import { VenueForm, type CurrentVenue } from './VenueForm.js';

// `GET /api/moderato/units/current`: the units of the address, highest first; a venue is the only (and lowest) level.
interface CurrentUnits {
  levels: readonly (CurrentVenue & { unitType: string })[];
}

/** The settings of the venue the address names. Outside a venue it lists the venues to open. */
export function VenuePage() {
  const { t } = useTranslation('backoffice');
  const { messages } = useShell();
  const { data, isPending } = useQuery({
    queryKey: ['moderato', 'units', 'current'],
    queryFn: ({ signal }) => appFetch<CurrentUnits>('/api/moderato/units/current', { signal }),
  });
  const venue = data?.levels.find(({ unitType }) => unitType === 'venue');
  // The right is on this venue only: the permissions of the user do not tell it.
  const access = useQuery({
    ...getVenueAccessQuery(),
    enabled: venue !== undefined,
    throwOnError: true,
  });

  return (
    <>
      <PageHeader title={t('venue.title')} description={t('venue.description')} />
      {isPending || access.isLoading ? (
        <Spinner label={t('settings.loading')} />
      ) : !venue ? (
        <PickVenueList />
      ) : access.data?.canManage ? (
        <VenueForm key={venue.id} venue={venue} />
      ) : (
        <Alert tone="danger" testId="venue-refused">
          {messages.error.forbidden}
        </Alert>
      )}
    </>
  );
}
