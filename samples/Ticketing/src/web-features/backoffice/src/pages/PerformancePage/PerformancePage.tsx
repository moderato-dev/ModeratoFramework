import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { FormProblem, useRouteParams } from '@moderato-dev/shell';
import {
  Alert,
  StatusBadge,
  Button,
  DescriptionList,
  PageHeader,
  Stack,
} from '@moderato-dev/ui-contracts/components';
import { useSuspenseQuery } from '@tanstack/react-query';
import {
  getHallQuery,
  getPerformanceQuery,
  putPerformanceOnSaleMutation,
} from '@ticketing/api/catalog';
import { performanceStateKind } from '../../lib/performanceStateKind.js';
import { performanceRoute as route } from '../../routes.js';
import { CancelPerformanceDialog } from './CancelPerformanceDialog.js';
import { PriceListForm } from './PriceListForm.js';

export function PerformancePage() {
  const { t } = useTranslation('backoffice');
  const { performanceId } = useRouteParams(route);
  const { data: performance } = useSuspenseQuery(getPerformanceQuery(performanceId));
  const { data: hall } = useSuspenseQuery(getHallQuery(performance.hallId));
  const invalidates = [getPerformanceQuery(performanceId).queryKey];
  const putOnSale = useApiMutation(putPerformanceOnSaleMutation(performanceId), { invalidates });
  return (
    <Stack gap="lg">
      <PageHeader
        title={performance.title}
        breadcrumbs={[
          { label: t('performances.title'), to: '/backoffice/performances' },
          { label: performance.title },
        ]}
        actions={
          <Stack direction="row">
            {performance.state === 'Draft' ? (
              <Button
                isPending={putOnSale.isPending}
                onPress={() => {
                  putOnSale.mutate({});
                }}
                testId="put-on-sale"
              >
                {t('performance.putOnSale')}
              </Button>
            ) : null}
            {performance.state === 'Draft' || performance.state === 'OnSale' ? (
              <CancelPerformanceDialog performanceId={performanceId} />
            ) : null}
          </Stack>
        }
      />
      <FormProblem error={putOnSale.error} />
      <DescriptionList
        items={[
          {
            term: t('performance.state'),
            description: (
              <StatusBadge kind={performanceStateKind[performance.state]}>
                {t(`state.${performance.state}`)}
              </StatusBadge>
            ),
          },
          { term: t('performance.hallName'), description: hall.name },
          {
            term: t('performance.starts.label'),
            description: t('performance.starts', { when: new Date(performance.startsAt) }),
          },
          {
            term: t('performance.ends.label'),
            description: t('performance.starts', { when: new Date(performance.endsAt) }),
          },
        ]}
      />
      {performance.state === 'Draft' ? (
        <PriceListForm performance={performance} zones={hall.zones.map((z) => z.name)} />
      ) : (
        <Alert tone="info">{t('prices.readOnly')}</Alert>
      )}
    </Stack>
  );
}
