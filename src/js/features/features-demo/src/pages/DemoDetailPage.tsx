import { useTranslation } from '@moderato/i18n';
import { DescriptionList, PageHeader, Stack } from '@moderato/ui-contracts';
import { useRouteParams } from '@moderato/shell';
import { useSuspenseQuery } from '@tanstack/react-query';
import { getDemo } from '../api/index.js';
import { demoDetailRoute as route } from '../routes.js';

export function DemoDetailPage() {
  const { t } = useTranslation('demo');
  const { id } = useRouteParams(route);
  const { data } = useSuspenseQuery(getDemo(id));
  return (
    <Stack gap="lg">
      <PageHeader title={data.name} breadcrumbs={[{ label: t('title'), to: '/demo' }, { label: data.name }]} />
      <DescriptionList items={[{ term: t('column.name'), description: data.name }]} />
    </Stack>
  );
}
