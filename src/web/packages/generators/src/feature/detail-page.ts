import type { FeatureNames } from '../names.js';

export function detailPage(n: FeatureNames) {
  return `import { useTranslation } from '@moderato-dev/i18n';
import { DescriptionList, PageHeader, Stack } from '@moderato-dev/ui-contracts/components';
import { useRouteParams } from '@moderato-dev/shell';
import { useSuspenseQuery } from '@tanstack/react-query';
import { get${n.item.pascal} } from '../../queries.js';
import { ${n.camel}DetailRoute as route } from '../../routes.js';

export function ${n.pascal}DetailPage() {
  const { t } = useTranslation('${n.kebab}');
  const { id } = useRouteParams(route);
  const { data } = useSuspenseQuery(get${n.item.pascal}(id));
  return (
    <Stack gap="lg">
      <PageHeader title={data.name} breadcrumbs={[{ label: t('title'), to: '/${n.kebab}' }, { label: data.name }]} />
      <DescriptionList items={[{ term: t('column.name'), description: data.name }]} />
    </Stack>
  );
}
`;
}
