import {
  ifMatch,
  isApiProblem,
  isBusinessProblem,
  problemText,
  useApiMutation,
} from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { canSave, UnsavedChangesGuard } from '@moderato-dev/shell';
import { Button, Card, Form, NumberField, Stack } from '@moderato-dev/ui-contracts';
import { useForm } from '@tanstack/react-form';
import { getPerformanceQuery, setPriceListMutation } from '@ticketing/api/catalog';
import type * as Model from '@ticketing/api/model';

type TicketType = Model.TicketType;
const ticketTypes: readonly TicketType[] = ['Adult', 'Child', 'Senior', 'Student'];

type Performance = Model.PerformanceResponse;

// Zone × ticket type grid of prices in euros (blank = not offered); saved with `If-Match` of the version the page read.
export function PriceListForm({
  performance,
  zones,
  onFailure,
}: {
  performance: Performance;
  zones: string[];
  onFailure: (message: string | undefined) => void;
}) {
  const { t } = useTranslation('backoffice');
  const cells = zones.flatMap((zone) => ticketTypes.map((type) => ({ zone, type })));
  const save = useApiMutation(
    setPriceListMutation(performance.performanceId, ifMatch(performance)),
    {
      setData: () => getPerformanceQuery(performance.performanceId).queryKey,
    },
  );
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
        return euros === null || euros === undefined
          ? []
          : [{ zone, ticketType: type, priceInCents: Math.round(euros * 100) }];
      });
      try {
        await save.mutateAsync({ prices });
        formApi.reset(value);
      } catch (error) {
        if (isApiProblem(error) && (error.status === 412 || error.status === 428)) {
          onFailure(t('prices.stale'));
        } else if (isBusinessProblem(error)) {
          onFailure(problemText(error, t('performance.failed')));
        }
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
                    onChange={(euros) => {
                      field.handleChange(field.state.value.map((v, j) => (j === i ? euros : v)));
                    }}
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
                <Button
                  type="submit"
                  isDisabled={!canSave(form)}
                  isPending={save.isPending}
                  testId="save-prices"
                >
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
