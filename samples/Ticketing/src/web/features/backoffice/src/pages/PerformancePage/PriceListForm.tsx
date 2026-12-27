import { ifMatch, useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import {
  canSave,
  FormField,
  SchemaForm,
  UnsavedChangesGuard,
  useSchemaForm,
} from '@moderato-dev/shell';
import { Button, Card, NumberField, Stack } from '@moderato-dev/ui-contracts/components';
import { useMemo } from 'react';
import { getPerformanceQuery, setPriceListMutation } from '@ticketing/api/catalog';
import type * as Model from '@ticketing/api/catalog';
import { currency } from '@ticketing/shared';
import { priceListSchema, priceMax } from './priceListSchema.js';

const centsPerEuro = 100;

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
  const schema = useMemo(() => priceListSchema(t), [t]);
  const form = useSchemaForm({
    schema,
    defaultValues: {
      prices: cells.map<number | null>(({ zone, type }) => {
        const price = performance.prices.find((p) => p.zone === zone && p.ticketType === type);
        return price ? price.priceInCents / centsPerEuro : null;
      }),
    },
    error: save.error,
    onSubmit: (value) => {
      const prices = cells.flatMap(({ zone, type }, i) => {
        const euros = value.prices[i];
        return euros === null || euros === undefined
          ? []
          : [{ zone, ticketType: type, priceInCents: Math.round(euros * centsPerEuro) }];
      });
      save.mutate(
        { prices },
        {
          onSuccess: () => {
            form.api.reset(value);
          },
        },
      );
    },
  });
  return (
    <Card title={t('prices.title')} headingLevel={2}>
      <SchemaForm of={form} title={t('prices.title')} problemsTitle={t('prices.title')}>
        <Stack direction="row" wrap>
          {cells.map(({ zone, type }, i) => (
            <FormField
              of={form}
              as={NumberField}
              key={`${zone}/${type}`}
              name={`prices[${i}]`}
              label={t('prices.cell', { zone, type: t(`ticketType.${type}`) })}
              minValue={0}
              maxValue={priceMax}
              step={0.5}
              formatOptions={{ style: 'currency', currency }}
              testId={`price-${zone}-${type}`}
            />
          ))}
        </Stack>
        <Stack direction="row">
          <form.api.Subscribe selector={(s) => [s.values, s.isSubmitting]}>
            {() => (
              <Button
                type="submit"
                isDisabled={!canSave(form.api)}
                isPending={save.isPending}
                testId="save-prices"
              >
                {t('prices.save')}
              </Button>
            )}
          </form.api.Subscribe>
        </Stack>

        <UnsavedChangesGuard form={form.api} />
      </SchemaForm>
    </Card>
  );
}
