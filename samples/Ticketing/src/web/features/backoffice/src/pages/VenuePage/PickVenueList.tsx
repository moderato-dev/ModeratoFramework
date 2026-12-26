import { useTranslation } from '@moderato-dev/i18n';
import { appFetch } from '@moderato-dev/shell';
import { Link, Text } from '@moderato-dev/ui-contracts/components';
import { useQuery } from '@tanstack/react-query';

// `GET /api/moderato/units/options`: the venues the user may see.
interface VenueOptions {
  items: readonly { id: string; slug: string; name: string }[];
}

// Outside a venue the header has no breadcrumb: the venues to open are listed here, at their own address.
export function PickVenueList() {
  const { t } = useTranslation('backoffice');
  const { data } = useQuery({
    queryKey: ['moderato', 'units', 'options', 'venue'],
    queryFn: ({ signal }) =>
      appFetch<VenueOptions>('/api/moderato/units/options?unitType=venue', { signal }),
  });
  return (
    <>
      <Text tone="muted" testId="venue-none">
        {t('venue.none')}
      </Text>
      {data?.items.map(({ id, slug, name }) => (
        <Link key={id} to={`/v/${slug}/venue`} isExternal testId={`venue-open-${slug}`}>
          {name}
        </Link>
      ))}
    </>
  );
}
