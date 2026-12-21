import { isBusinessProblem, problemText, useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import {
  applyServerErrors,
  bindField,
  errorSummaryOf,
  rules,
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
import { useState } from 'react';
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
const codePattern = /^[A-Za-z0-9-]+$/;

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
  const form = useForm({
    defaultValues: {
      code: '',
      percentage: null as number | null,
      validFrom: null as string | null,
      validUntil: null as string | null,
      maxRedemptions: null as number | null,
    },
    onSubmit: async ({ value, formApi }) => {
      setFailure(undefined);
      try {
        await create.mutateAsync({
          code: value.code.trim(),
          percentage: value.percentage ?? 0,
          validFrom: new Date(`${value.validFrom ?? ''}T00:00`).toISOString(),
          validUntil: new Date(`${value.validUntil ?? ''}T23:59`).toISOString(),
          maxRedemptions: value.maxRedemptions ?? 0,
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
          <form.Field
            name="code"
            validators={{
              onSubmit: ({ value }) =>
                rules.required(t('code.codeRequired'))({ value }) ??
                rules.pattern(codePattern, t('code.codeInvalid'))({ value }),
            }}
          >
            {(field) => (
              <TextField
                {...bindField<string>(field)}
                label={t('code.code')}
                isRequired
                maxLength={32}
                pattern="[A-Za-z0-9\-]+"
                autoComplete="off"
                testId="code-code"
              />
            )}
          </form.Field>
          <form.Field
            name="percentage"
            validators={{
              onSubmit: ({ value }) =>
                value === null || value < 1 || value > 100
                  ? t('code.percentageRequired')
                  : undefined,
            }}
          >
            {(field) => (
              <NumberField
                {...bindField<number | null>(field)}
                label={t('code.percentage')}
                isRequired
                minValue={1}
                maxValue={100}
                step={1}
                testId="code-percentage"
              />
            )}
          </form.Field>
          <form.Field
            name="validFrom"
            validators={{ onSubmit: rules.required(t('code.dateRequired')) }}
          >
            {(field) => (
              <DateField
                {...bindField<string | null>(field)}
                label={t('code.validFrom')}
                isRequired
                testId="code-from"
              />
            )}
          </form.Field>
          <form.Field
            name="validUntil"
            validators={{ onSubmit: rules.required(t('code.dateRequired')) }}
          >
            {(field) => (
              <DateField
                {...bindField<string | null>(field)}
                label={t('code.validUntil')}
                isRequired
                testId="code-until"
              />
            )}
          </form.Field>
          <form.Field
            name="maxRedemptions"
            validators={{
              onSubmit: ({ value }) =>
                value === null || value < 1 ? t('code.maxRequired') : undefined,
            }}
          >
            {(field) => (
              <NumberField
                {...bindField<number | null>(field)}
                label={t('code.maxRedemptions')}
                isRequired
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
