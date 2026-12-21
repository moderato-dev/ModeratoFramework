import { problemText, useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { useRouteParams } from '@moderato-dev/shell';
import {
  Alert,
  Badge,
  Button,
  DescriptionList,
  PageHeader,
  Stack,
} from '@moderato-dev/ui-contracts';
import { useSuspenseQuery } from '@tanstack/react-query';
import { useState } from 'react';
import {
  getHallQuery,
  getPerformanceQuery,
  putPerformanceOnSaleMutation,
} from '@ticketing/api/catalog';
import { performanceStateTone } from '../../lib/performanceStateTone.js';
import { performanceRoute as route } from '../../routes.js';
import { CancelPerformanceDialog } from './CancelPerformanceDialog.js';
import { PriceListForm } from './PriceListForm.js';

export function PerformancePage() {
  const { t } = useTranslation('backoffice');
  const { performanceId } = useRouteParams(route);
  const { data: performance } = useSuspenseQuery(getPerformanceQuery(performanceId));
  const { data: hall } = useSuspenseQuery(getHallQuery(performance.hallId));
  const [failure, setFailure] = useState<string | undefined>();
  const invalidates = [getPerformanceQuery(performanceId).queryKey];
  const putOnSale = useApiMutation(putPerformanceOnSaleMutation(performanceId), { invalidates });
  const act = async (run: () => Promise<unknown>) => {
    setFailure(undefined);
    try {
      await run();
    } catch (error) {
      setFailure(problemText(error, t('performance.failed')));
    }
  };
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
                onPress={() => void act(() => putOnSale.mutateAsync({}))}
                testId="put-on-sale"
              >
                {t('performance.putOnSale')}
              </Button>
            ) : null}
            {performance.state === 'Draft' || performance.state === 'OnSale' ? (
              <CancelPerformanceDialog performanceId={performanceId} onFailure={setFailure} />
            ) : null}
          </Stack>
        }
      />
      {failure ? (
        <Alert tone="danger" live="assertive">
          {failure}
        </Alert>
      ) : null}
      <DescriptionList
        items={[
          {
            term: t('performance.state'),
            description: (
              <Badge tone={performanceStateTone[performance.state]}>
                {t(`state.${performance.state}`)}
              </Badge>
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
        <PriceListForm
          performance={performance}
          zones={hall.zones.map((z) => z.name)}
          onFailure={setFailure}
        />
      ) : (
        <Alert tone="info">{t('prices.readOnly')}</Alert>
      )}
    </Stack>
  );
}
