import { useTranslation } from '@moderato-dev/i18n';
import {
  bindField,
  FormErrorSummary,
  FormProblem,
  schemaValidation,
  UnsavedChangesGuard,
  useFieldErrors,
} from '@moderato-dev/shell';
import { Form, Stack } from '@moderato-dev/ui-contracts/components';
import { TemplateField } from '@moderato-dev/ui-markdown-contracts/components';
import { useForm } from '@tanstack/react-form';
import { useEffect, useMemo, useRef } from 'react';
import type { TemplateTextResponse } from '../../api/generated/notification-templates/index.js';
import type { Reach } from '../../lib/reach.js';
import { TemplateTextActions } from './TemplateTextActions.js';
import { maxBody, maxTitle, templateTextSchema } from './templateTextSchema.js';
import { TemplateTextVersions } from './TemplateTextVersions.js';
import { OriginalText } from './OriginalText.js';
import { TryTemplateText } from './TryTemplateText.js';
import { fieldOptions } from './fieldOptions.js';
import { useSaveTemplateText } from './useSaveTemplateText.js';
import { useTryTemplateText } from './useTryTemplateText.js';

interface TemplateTextEditorProps {
  reach: Reach;
  text: TemplateTextResponse;
}

export function TemplateTextEditor({ reach, text }: TemplateTextEditorProps) {
  const { t } = useTranslation('notification-templates');
  const resetForm = useRef<() => void>(null);
  const save = useSaveTemplateText(reach, text, resetForm);
  const tries = useTryTemplateText(reach, text);
  const { change } = save;
  // The server names the field of a wrong text: only the last answer counts.
  const forget = () => {
    change.reset();
    tries.preview.reset();
  };
  const schema = useMemo(() => templateTextSchema(t), [t]);
  const form = useForm({
    defaultValues: { title: text.title, body: text.body },
    ...schemaValidation(schema),
    onSubmit: ({ value }) => {
      forget();
      change.mutate(schema.parse(value));
    },
  });
  useEffect(() => {
    resetForm.current = () => {
      form.reset(form.state.values);
    };
  }, [form]);
  const use = (title: string, body: string) => {
    form.setFieldValue('title', title);
    form.setFieldValue('body', body);
  };
  const serverErrors = useFieldErrors(change.error ?? tries.preview.error);
  const common = { isRequired: true, isReadOnly: !text.canEdit };
  const fields = useMemo(() => fieldOptions(text.fields), [text.fields]);
  const onUse = text.canEdit ? use : undefined;
  return (
    <Stack gap="lg">
      <Form
        aria-label={text.name}
        onSubmit={() => void form.handleSubmit()}
        summary={
          <>
            <FormProblem error={change.error} testId="template-text-problem" />
            <FormErrorSummary form={form} title={text.name} />
          </>
        }
      >
        <Stack gap="md">
          <form.Field name="title">
            {(field) => (
              <TemplateField
                {...bindField<string>(field, serverErrors)}
                {...common}
                label={t('title.field')}
                fields={fields}
                maxLength={maxTitle}
                testId="template-text-title"
              />
            )}
          </form.Field>
          <form.Field name="body">
            {(field) => (
              <TemplateField
                {...bindField<string>(field, serverErrors)}
                {...common}
                label={t('body')}
                description={t('body.help')}
                fields={fields}
                rows={6}
                maxLength={maxBody}
                testId="template-text-body"
              />
            )}
          </form.Field>
          {text.canEdit ? (
            <form.Subscribe selector={(state) => state}>
              {() => <TemplateTextActions form={form} reach={reach} text={text} save={save} />}
            </form.Subscribe>
          ) : null}
        </Stack>
        <UnsavedChangesGuard form={form} />
      </Form>
      <TryTemplateText
        tries={tries}
        onPreview={() => {
          forget();
          tries.preview.mutate(form.state.values);
        }}
      />
      <OriginalText text={text} onUse={onUse} />
      <TemplateTextVersions reach={reach} text={text} onUse={onUse} />
    </Stack>
  );
}
