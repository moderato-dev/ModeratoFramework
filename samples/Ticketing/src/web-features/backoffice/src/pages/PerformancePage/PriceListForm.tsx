import { ifMatch, useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { canSave, FormProblem, UnsavedChangesGuard } from '@moderato-dev/shell';
import { Button, Card, Form, NumberField, Stack } from '@moderato-dev/ui-contracts/components';
import { useForm } from '@tanstack/react-form';
import { getPerformanceQuery, setPriceListMutation } from '@ticketing/api/catalog';
import type * as Model from '@ticketing/api/model';
import { currency } from '@ticketing/shared';

type TicketType = Model.TicketType;
const ticketTypes: readonly TicketType[] = ['Adult', 'Child', 'Senior', 'Student'];

type Performance = Model.PerformanceResponse;

// Zone × ticket type grid of prices in euros (blank = not offered); saved with `If-Match` of the version the page read.
export function PriceListForm({
  performance,
  zones,
}: {
  performance: Performance;
  zones: string[];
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
    onSubmit: ({ value, formApi }) => {
      const prices = cells.flatMap(({ zone, type }, i) => {
        const euros = value.prices[i];
        return euros === null || euros === undefined
          ? []
          : [{ zone, ticketType: type, priceInCents: Math.round(euros * 100) }];
      });
      save.mutate(
        { prices },
        {
          onSuccess: () => {
            formApi.reset(value);
          },
        },
      );
    },
  });
  return (
    <Card title={t('prices.title')} headingLevel={2}>
      <Form
        aria-label={t('prices.title')}
        onSubmit={() => void form.handleSubmit()}
        summary={<FormProblem error={save.error} />}
      >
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
                    formatOptions={{ style: 'currency', currency }}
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
