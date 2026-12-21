import { isBusinessProblem, problemText, useApiMutation } from '@moderato-dev/api';
import { useTranslation, type Translation } from '@moderato-dev/i18n';
import {
  applyServerErrors,
  bindField,
  errorSummaryOf,
  fieldConstraints,
  schemaValidation,
  useRouteSearch,
} from '@moderato-dev/shell';
import {
  Alert,
  Button,
  Card,
  EmptyState,
  ErrorSummary,
  Form,
  NumberField,
  PageHeader,
  Stack,
  Table,
  TextField,
  type TableColumn,
} from '@moderato-dev/ui-contracts';
import { useForm } from '@tanstack/react-form';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useMemo, useState } from 'react';
import { z } from 'zod/mini';
import { catalogQueries, createHallMutation } from '@ticketing/api/catalog';
import type * as Model from '@ticketing/api/model';
import { listHalls } from '../../queries.js';
import { Pager } from '../../components/Pager.js';
import { hallsRoute as route } from '../../routes.js';

type Hall = Model.HallListItem;

// One zone of `rows` rows (A, B, …) with `seatsPerRow` seats each (A1, A2, …): seat labels are unique within the hall.
const zoneOf = (name: string, rows: number, seatsPerRow: number): Model.ZoneLayout => ({
  name,
  rows: Array.from({ length: rows }, (_, r) => {
    const label = String.fromCharCode(65 + r);
    return {
      label,
      seats: Array.from({ length: seatsPerRow }, (_s, s) => `${label}${String(s + 1)}`),
    };
  }),
});

const hallNameMaxLength = 128;
const zoneNameMaxLength = 100;
const rowsMax = 26; // rows are labelled A–Z
const seatsPerRowMax = 50;
const hallCapacityMax = 500;

const createHallSchema = (t: Translation<'backoffice'>['t']) => {
  const rows = t('hall.rowsRequired');
  const seats = t('hall.seatsRequired');
  return z
    .object({
      name: z
        .string()
        .check(
          z.trim(),
          z.minLength(1, t('hall.nameRequired')),
          z.maxLength(hallNameMaxLength, t('form.tooLong', { max: hallNameMaxLength })),
        ),
      zone: z
        .string()
        .check(
          z.trim(),
          z.minLength(1, t('hall.zoneRequired')),
          z.maxLength(zoneNameMaxLength, t('form.tooLong', { max: zoneNameMaxLength })),
        ),
      rows: z.number(rows).check(z.int(rows), z.minimum(1, rows), z.maximum(rowsMax, rows)),
      seatsPerRow: z
        .number(seats)
        .check(z.int(seats), z.minimum(1, seats), z.maximum(seatsPerRowMax, seats)),
    })
    .check(
      z.refine((hall) => hall.rows * hall.seatsPerRow <= hallCapacityMax, {
        error: t('hall.tooBig'),
        path: ['seatsPerRow'],
      }),
    );
};

export function HallsPage() {
  const { t } = useTranslation('backoffice');
  const { page } = useRouteSearch(route);
  const { data, isPending } = useQuery({ ...listHalls(page), placeholderData: keepPreviousData });
  const columns: TableColumn<Hall>[] = [
    { id: 'name', header: t('halls.column.name'), isRowHeader: true, cell: (h) => h.name },
    {
      id: 'capacity',
      header: t('halls.column.capacity'),
      align: 'end',
      cell: (h) => String(h.capacity),
    },
  ];
  return (
    <Stack gap="lg">
      <PageHeader title={t('halls.title')} description={t('halls.description')} />
      <Table
        caption={t('halls.title')}
        columns={columns}
        rows={data?.items ?? []}
        getRowId={(h) => h.hallId}
        isLoading={isPending}
        emptyState={<EmptyState title={t('halls.empty')} />}
      />
      <Pager data={data} to={route.fullPath} />
      <CreateHall />
    </Stack>
  );
}

function CreateHall() {
  const { t } = useTranslation('backoffice');
  const create = useApiMutation(createHallMutation(), { invalidates: [catalogQueries.all()] });
  const [failure, setFailure] = useState<string | undefined>();
  const schema = useMemo(() => createHallSchema(t), [t]);
  const form = useForm({
    defaultValues: {
      name: '',
      zone: '',
      rows: null as number | null,
      seatsPerRow: null as number | null,
    },
    ...schemaValidation(schema),
    onSubmit: async ({ value, formApi }) => {
      setFailure(undefined);
      const hall = schema.parse(value);
      try {
        await create.mutateAsync({
          name: hall.name,
          zones: [zoneOf(hall.zone, hall.rows, hall.seatsPerRow)],
        });
        formApi.reset();
      } catch (error) {
        const unmatched = applyServerErrors(formApi, error);
        if (unmatched.length > 0 || isBusinessProblem(error)) {
          setFailure(problemText(error, t('halls.failed')));
        }
      }
    },
  });
  return (
    <Card title={t('hall.form')} headingLevel={2}>
      <Form
        aria-label={t('hall.form')}
        onSubmit={() => void form.handleSubmit()}
        summary={
          <form.Subscribe selector={(s) => s.submissionAttempts}>
            {() => <ErrorSummary title={t('hall.form')} errors={errorSummaryOf(form)} />}
          </form.Subscribe>
        }
      >
        <Stack gap="md">
          {failure ? (
            <Alert tone="danger" live="assertive">
              {failure}
            </Alert>
          ) : null}
          <form.Field name="name">
            {(field) => (
              <TextField
                {...bindField<string>(field)}
                {...fieldConstraints(schema.shape.name)}
                label={t('hall.name')}
                testId="hall-name"
              />
            )}
          </form.Field>
          <form.Field name="zone">
            {(field) => (
              <TextField
                {...bindField<string>(field)}
                {...fieldConstraints(schema.shape.zone)}
                label={t('hall.zone')}
                testId="hall-zone"
              />
            )}
          </form.Field>
          <form.Field name="rows">
            {(field) => (
              <NumberField
                {...bindField<number | null>(field)}
                {...fieldConstraints(schema.shape.rows)}
                label={t('hall.rows')}
                minValue={1}
                maxValue={rowsMax}
                step={1}
                testId="hall-rows"
              />
            )}
          </form.Field>
          <form.Field name="seatsPerRow">
            {(field) => (
              <NumberField
                {...bindField<number | null>(field)}
                {...fieldConstraints(schema.shape.seatsPerRow)}
                label={t('hall.seatsPerRow')}
                minValue={1}
                maxValue={seatsPerRowMax}
                step={1}
                testId="hall-seats"
              />
            )}
          </form.Field>
          <Stack direction="row">
            <Button type="submit" isPending={create.isPending} testId="create-hall">
              {t('hall.submit')}
            </Button>
          </Stack>
        </Stack>
      </Form>
    </Card>
  );
}
