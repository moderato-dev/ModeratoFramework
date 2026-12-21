import { ifMatch, isApiProblem, useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { canSave, UnsavedChangesGuard, useRouteParams } from '@moderato-dev/shell';
import { Alert, Badge, Button, Card, DescriptionList, Dialog, Form, NumberField, PageHeader, Stack } from '@moderato-dev/ui-contracts';
import { useForm } from '@tanstack/react-form';
import { useSuspenseQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { getHall, getPerformance } from '../../api/index.js';
import { cancelPerformance, putPerformanceOnSale, setPriceList } from '../../api/generated/index.js';
import type * as Model from '../../api/generated/model/index.js';
import { isBusinessProblem, problemText } from '../../lib/format.js';
import { performanceRoute as route } from '../../routes.js';
import { stateTone } from '../PerformancesPage/PerformancesPage.js';

type TicketType = Model.TicketType;
const ticketTypes: readonly TicketType[] = ['Adult', 'Child', 'Senior', 'Student'];

export function PerformancePage() {
  const { t } = useTranslation('backoffice');
  const { performanceId } = useRouteParams(route);
  const { data: performance } = useSuspenseQuery(getPerformance(performanceId));
  const { data: hall } = useSuspenseQuery(getHall(performance.hallId));
  const [failure, setFailure] = useState<string | undefined>();
  const invalidates = [getPerformance(performanceId).queryKey];
  const putOnSale = useApiMutation((v: { performanceId: string }, init) => putPerformanceOnSale(v.performanceId, init), { invalidates });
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
        breadcrumbs={[{ label: t('performances.title'), to: '/backoffice/performances' }, { label: performance.title }]}
        actions={
          <Stack direction="row">
            {performance.state === 'Draft' ? (
              <Button isPending={putOnSale.isPending} onPress={() => void act(() => putOnSale.mutateAsync({ performanceId }))} testId="put-on-sale">
                {t('performance.putOnSale')}
              </Button>
            ) : null}
            {performance.state === 'Draft' || performance.state === 'OnSale' ? <CancelPerformance performanceId={performanceId} onFailure={setFailure} /> : null}
          </Stack>
        }
      />
      {failure ? <Alert tone="danger" live="assertive">{failure}</Alert> : null}
      <DescriptionList
        items={[
          { term: t('performance.state'), description: <Badge tone={stateTone[performance.state]}>{t(`state.${performance.state}`)}</Badge> },
          { term: t('performance.hallName'), description: hall.name },
          { term: t('performance.starts.label'), description: t('performance.starts', { when: new Date(performance.startsAt) }) },
          { term: t('performance.ends.label'), description: t('performance.starts', { when: new Date(performance.endsAt) }) },
        ]}
      />
      {performance.state === 'Draft' ? <PriceList performance={performance} zones={hall.zones.map((z) => z.name)} onFailure={setFailure} /> : <Alert tone="info">{t('prices.readOnly')}</Alert>}
    </Stack>
  );
}

function CancelPerformance({ performanceId, onFailure }: { performanceId: string; onFailure: (message: string) => void }) {
  const { t } = useTranslation('backoffice');
  const [isOpen, setOpen] = useState(false);
  const cancel = useApiMutation((v: { performanceId: string }, init) => cancelPerformance(v.performanceId, init), { invalidates: [getPerformance(performanceId).queryKey] });
  return (
    <>
      <Button variant="danger" onPress={() => { setOpen(true); }} testId="cancel-performance">
        {t('performance.cancel')}
      </Button>
      <Dialog
        isOpen={isOpen}
        onOpenChange={setOpen}
        title={t('performance.cancel.title')}
        role="alertdialog"
        actions={
          <>
            <Button variant="secondary" onPress={() => { setOpen(false); }}>
              {t('performance.cancel.keep')}
            </Button>
            <Button
              variant="danger"
              isPending={cancel.isPending}
              onPress={() => {
                cancel.mutateAsync({ performanceId }).catch((error: unknown) => { onFailure(problemText(error, t('performance.failed'))); }).finally(() => { setOpen(false); });
              }}
            >
              {t('performance.cancel.confirm')}
            </Button>
          </>
        }
      >
        {t('performance.cancel.body')}
      </Dialog>
    </>
  );
}

type Performance = Model.PerformanceResponse;

/** Zone × ticket type grid of prices in euros (blank = not offered); saved with `If-Match` of the version the page read. */
function PriceList({ performance, zones, onFailure }: { performance: Performance; zones: string[]; onFailure: (message: string | undefined) => void }) {
  const { t } = useTranslation('backoffice');
  const cells = zones.flatMap((zone) => ticketTypes.map((type) => ({ zone, type })));
  const save = useApiMutation((v: { performanceId: string; body: Parameters<typeof setPriceList>[1]; current: Parameters<typeof ifMatch>[0] }, init) => setPriceList(v.performanceId, v.body, { ...init, ...ifMatch(v.current) }), {
    setData: (_data, variables) => getPerformance(variables.performanceId).queryKey,
  });
  const form = useForm({
    defaultValues: {
      prices: cells.map<number | null>(({ zone, type }) => {
        const price = performance.prices.find((p) => p.zone === zone && p.ticketType === type);
        return price ? price.priceInCents / 100 : null;
      }),
    },
    onSubmit: async ({ value, formApi }) => {
      onFailure(undefined);
      const prices = cells.flatMap(({ zone, type }, i) => {
        const euros = value.prices[i];
        return euros === null || euros === undefined ? [] : [{ zone, ticketType: type, priceInCents: Math.round(euros * 100) }];
      });
      try {
        await save.mutateAsync({ performanceId: performance.performanceId, body: { prices }, current: performance });
        formApi.reset(value);
      } catch (error) {
        if (isApiProblem(error) && (error.status === 412 || error.status === 428)) onFailure(t('prices.stale'));
        else if (isBusinessProblem(error)) onFailure(problemText(error, t('performance.failed')));
      }
    },
  });
  return (
    <Card title={t('prices.title')} headingLevel={2}>
      <Form aria-label={t('prices.title')} onSubmit={() => void form.handleSubmit()}>
        <Stack gap="md">
          <form.Field name="prices">
            {(field) => (
              <Stack direction="row" wrap>
                {cells.map(({ zone, type }, i) => (
                  <NumberField
                    key={`${zone}/${type}`}
                    name={`price-${String(i)}`}
                    label={t('prices.cell', { zone, type: t(`ticketType.${type}`) })}
                    value={field.state.value[i] ?? null}
                    minValue={0}
                    step={0.5}
                    formatOptions={{ style: 'currency', currency: 'EUR' }}
                    onChange={(euros) => { field.handleChange(field.state.value.map((v, j) => (j === i ? euros : v))); }}
                    onBlur={field.handleBlur}
                    testId={`price-${zone}-${type}`}
                  />
                ))}
              </Stack>
            )}
          </form.Field>
          <Stack direction="row">
            <form.Subscribe selector={(s) => [s.values, s.isSubmitting]}>
              {() => (
                <Button type="submit" isDisabled={!canSave(form)} isPending={save.isPending} testId="save-prices">
                  {t('prices.save')}
                </Button>
              )}
            </form.Subscribe>
          </Stack>
        </Stack>
        <UnsavedChangesGuard form={form} />
      </Form>
    </Card>
  );
}
