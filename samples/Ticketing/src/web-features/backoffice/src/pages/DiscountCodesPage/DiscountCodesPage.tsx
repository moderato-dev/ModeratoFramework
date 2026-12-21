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
  Badge,
  Button,
  Card,
  DateField,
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
import type * as Model from '@ticketing/api/model';
import {
  createDiscountCodeMutation,
  deactivateDiscountCode,
  reservationsQueries,
} from '@ticketing/api/reservations';
import { findDiscountCodes } from '../../queries.js';
import { Pager } from '../../components/Pager.js';
import { discountCodesRoute as route } from '../../routes.js';

type Item = Model.DiscountCodeListItem;
const codeMaxLength = 32;
const codePattern = /^[A-Za-z0-9-]+$/;
const percentageMax = 100;

const createCodeSchema = (t: Translation<'backoffice'>['t']) => {
  const date = z.string(t('code.dateRequired')).check(z.minLength(1, t('code.dateRequired')));
  const percentage = t('code.percentageRequired');
  return z.object({
    code: z
      .string()
      .check(
        z.trim(),
        z.minLength(1, t('code.codeRequired')),
        z.maxLength(codeMaxLength, t('form.tooLong', { max: codeMaxLength })),
        z.regex(codePattern, t('code.codeInvalid')),
      ),
    percentage: z
      .number(percentage)
      .check(z.int(percentage), z.minimum(1, percentage), z.maximum(percentageMax, percentage)),
    validFrom: date,
    validUntil: date,
    maxRedemptions: z
      .number(t('code.maxRequired'))
      .check(z.int(t('code.maxRequired')), z.minimum(1, t('code.maxRequired'))),
  });
};

export function DiscountCodesPage() {
  const { t } = useTranslation('backoffice');
  const { page } = useRouteSearch(route);
  const { data, isPending } = useQuery({
    ...findDiscountCodes(page),
    placeholderData: keepPreviousData,
  });
  const deactivate = useApiMutation(
    (v: { discountCodeId: string }, init) => deactivateDiscountCode(v.discountCodeId, init),
    { invalidates: [reservationsQueries.all()] },
  );
  const columns: TableColumn<Item>[] = [
    { id: 'code', header: t('codes.column.code'), isRowHeader: true, cell: (c) => c.code },
    {
      id: 'percentage',
      header: t('codes.column.percentage'),
      cell: (c) => t('codes.percentage', { percentage: c.percentage }),
    },
    {
      id: 'redemptions',
      header: t('codes.column.redemptions'),
      cell: (c) => t('codes.redemptions', { used: c.redemptions, max: c.maxRedemptions }),
    },
    {
      id: 'validUntil',
      header: t('codes.column.validUntil'),
      cell: (c) => t('performance.starts', { when: new Date(c.validUntil) }),
    },
    {
      id: 'state',
      header: t('codes.column.state'),
      cell: (c) => (
        <Badge tone={c.isActive ? 'success' : 'neutral'}>
          {c.isActive ? t('codes.active') : t('codes.inactive')}
        </Badge>
      ),
    },
    {
      id: 'actions',
      header: '',
      cell: (c) =>
        c.isActive ? (
          <Button
            size="sm"
            variant="secondary"
            aria-label={t('codes.deactivate', { code: c.code })}
            onPress={() => void deactivate.mutateAsync({ discountCodeId: c.discountCodeId })}
          >
            {t('codes.deactivateShort')}
          </Button>
        ) : null,
    },
  ];
  return (
    <Stack gap="lg">
      <PageHeader title={t('codes.title')} description={t('codes.description')} />
      <Table
        caption={t('codes.title')}
        columns={columns}
        rows={data?.items ?? []}
        getRowId={(c) => c.discountCodeId}
        isLoading={isPending}
        emptyState={<EmptyState title={t('codes.empty')} />}
      />
      <Pager data={data} to={route.fullPath} />
      <CreateCode />
    </Stack>
  );
}

function CreateCode() {
  const { t } = useTranslation('backoffice');
  const create = useApiMutation(createDiscountCodeMutation(), {
    invalidates: [reservationsQueries.all()],
  });
  const [failure, setFailure] = useState<string | undefined>();
  const schema = useMemo(() => createCodeSchema(t), [t]);
  const form = useForm({
    defaultValues: {
      code: '',
      percentage: null as number | null,
      validFrom: null as string | null,
      validUntil: null as string | null,
      maxRedemptions: null as number | null,
    },
    ...schemaValidation(schema),
    onSubmit: async ({ value, formApi }) => {
      setFailure(undefined);
      const valid = schema.parse(value);
      try {
        await create.mutateAsync({
          ...valid,
          validFrom: new Date(`${valid.validFrom}T00:00`).toISOString(),
          validUntil: new Date(`${valid.validUntil}T23:59`).toISOString(),
        });
        formApi.reset();
      } catch (error) {
        const unmatched = applyServerErrors(formApi, error);
        if (unmatched.length > 0 || isBusinessProblem(error)) {
          setFailure(problemText(error, t('codes.failed')));
        }
      }
    },
  });
  return (
    <Card title={t('code.form')} headingLevel={2}>
      <Form
        aria-label={t('code.form')}
        onSubmit={() => void form.handleSubmit()}
        summary={
          <form.Subscribe selector={(s) => s.submissionAttempts}>
            {() => <ErrorSummary title={t('code.form')} errors={errorSummaryOf(form)} />}
          </form.Subscribe>
        }
      >
        <Stack gap="md">
          {failure ? (
            <Alert tone="danger" live="assertive">
              {failure}
            </Alert>
          ) : null}
          <form.Field name="code">
            {(field) => (
              <TextField
                {...bindField<string>(field)}
                {...fieldConstraints(schema.shape.code)}
                label={t('code.code')}
                pattern="[A-Za-z0-9\-]+"
                autoComplete="off"
                testId="code-code"
              />
            )}
          </form.Field>
          <form.Field name="percentage">
            {(field) => (
              <NumberField
                {...bindField<number | null>(field)}
                {...fieldConstraints(schema.shape.percentage)}
                label={t('code.percentage')}
                minValue={1}
                maxValue={percentageMax}
                step={1}
                testId="code-percentage"
              />
            )}
          </form.Field>
          <form.Field name="validFrom">
            {(field) => (
              <DateField
                {...bindField<string | null>(field)}
                {...fieldConstraints(schema.shape.validFrom)}
                label={t('code.validFrom')}
                testId="code-from"
              />
            )}
          </form.Field>
          <form.Field name="validUntil">
            {(field) => (
              <DateField
                {...bindField<string | null>(field)}
                {...fieldConstraints(schema.shape.validUntil)}
                label={t('code.validUntil')}
                testId="code-until"
              />
            )}
          </form.Field>
          <form.Field name="maxRedemptions">
            {(field) => (
              <NumberField
                {...bindField<number | null>(field)}
                {...fieldConstraints(schema.shape.maxRedemptions)}
                label={t('code.maxRedemptions')}
                minValue={1}
                step={1}
                testId="code-max"
              />
            )}
          </form.Field>
          <Stack direction="row">
            <Button type="submit" isPending={create.isPending} testId="create-code">
              {t('code.submit')}
            </Button>
          </Stack>
        </Stack>
      </Form>
    </Card>
  );
}
