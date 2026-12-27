import { useTranslation } from '@moderato-dev/i18n';
import {
  bindField,
  FormErrorSummary,
  FormProblem,
  UnsavedChangesGuard,
  useSchemaForm,
} from '@moderato-dev/shell';
import { Form, Stack } from '@moderato-dev/ui-contracts/components';
import { TemplateField } from '@moderato-dev/ui-markdown-contracts/components';
import { useEffect, useMemo, useRef } from 'react';
import type { MailTextResponse } from '../../api/generated/mail-templates/index.js';
import { fieldOptions } from '../../lib/fieldOptions.js';
import type { Reach } from '../../lib/reach.js';
import { MailTextActions } from './MailTextActions.js';
import { maxBody, maxSubject, mailTextSchema } from './mailTextSchema.js';
import { MailTextVersions } from './MailTextVersions.js';
import { mailBlocks } from './mailBlocks.js';
import { OriginalText } from './OriginalText.js';
import { TryMailText } from './TryMailText.js';
import { useSaveMailText } from './useSaveMailText.js';
import { useTryMailText } from './useTryMailText.js';

interface MailTextEditorProps {
  reach: Reach;
  text: MailTextResponse;
}

export function MailTextEditor({ reach, text }: MailTextEditorProps) {
  const { t } = useTranslation('mail-templates');
  const resetForm = useRef<() => void>(null);
  const save = useSaveMailText(reach, text, resetForm);
  const tries = useTryMailText(reach, text);
  const { change } = save;
  // The server names the field of a wrong text: only the last answer counts.
  const forget = () => {
    change.reset();
    tries.preview.reset();
    tries.test.reset();
  };
  const schema = useMemo(() => mailTextSchema(t), [t]);
  const form = useSchemaForm({
    schema,
    defaultValues: { subject: text.subject, body: text.body },
    error: change.error ?? tries.preview.error ?? tries.test.error,
    onSubmit: (values) => {
      forget();
      change.mutate(values);
    },
  });
  useEffect(() => {
    resetForm.current = () => {
      form.api.reset(form.api.state.values);
    };
  }, [form]);
  const use = (subject: string, body: string) => {
    form.api.setFieldValue('subject', subject);
    form.api.setFieldValue('body', body);
  };
  const common = { isRequired: true, isReadOnly: !text.canEdit };
  const blocks = useMemo(() => mailBlocks(t), [t]);
  const onUse = text.canEdit ? use : undefined;
  return (
    <Stack gap="lg">
      <Form
        aria-label={text.name}
        onSubmit={() => void form.api.handleSubmit()}
        summary={
          <>
            <FormProblem error={change.error} testId="mail-text-problem" />
            <FormErrorSummary form={form.api} title={text.name} />
          </>
        }
      >
        <Stack gap="md">
          <form.api.Field name="subject">
            {(field) => (
              <TemplateField
                {...bindField<string>(field, form.serverErrors)}
                {...common}
                label={t('subject')}
                fields={fieldOptions(text.fields, field.state.value)}
                maxLength={maxSubject}
                testId="mail-text-subject"
              />
            )}
          </form.api.Field>
          <form.api.Field name="body">
            {(field) => (
              <TemplateField
                {...bindField<string>(field, form.serverErrors)}
                {...common}
                label={t('body')}
                description={t('body.help')}
                fields={fieldOptions(text.fields, field.state.value)}
                blocks={blocks}
                rows={16}
                maxLength={maxBody}
                testId="mail-text-body"
              />
            )}
          </form.api.Field>
          {text.canEdit ? (
            <form.api.Subscribe selector={(state) => state}>
              {() => <MailTextActions form={form.api} reach={reach} text={text} save={save} />}
            </form.api.Subscribe>
          ) : null}
        </Stack>
        <UnsavedChangesGuard form={form.api} />
      </Form>
      <TryMailText
        tries={tries}
        onPreview={() => {
          forget();
          tries.preview.mutate(form.api.state.values);
        }}
        onSendTest={() => {
          forget();
          tries.test.mutate(form.api.state.values);
        }}
      />
      <OriginalText text={text} onUse={onUse} />
      <MailTextVersions reach={reach} text={text} onUse={onUse} />
    </Stack>
  );
}
