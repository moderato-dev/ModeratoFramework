import { Button, Stack } from '@moderato-dev/ui-contracts/components';
import { useMemo, type ReactNode } from 'react';
import type { $ZodType, output } from 'zod/v4/core';
import { useShell } from '../context.js';
import { canSave } from '../form.js';
import { UnsavedChangesGuard } from '../guard.js';
import { SchemaForm } from '../schema-form/schema-form.js';
import { useSchemaForm, type SchemaFormApi } from '../schema-form/use-schema-form.js';
import type { SettingOrigin } from './use-setting-field.js';

/** The form that `SettingsForm` gives its fields: pass it as `of`. */
export interface SettingsFormApi<TValues, TOrigin extends string> extends SchemaFormApi<TValues> {
  origins: Readonly<Record<TOrigin, SettingOrigin>>;
}

/** What `SettingsForm` needs of the mutation of `useApiMutation`. */
export interface SettingsSave<TChange> {
  mutate: (change: TChange, options: { onSuccess: () => void }) => void;
  error: unknown;
  isPending: boolean;
}

export interface SettingsFormProps<
  TValues extends object,
  TSchema extends $ZodType<unknown, TValues>,
  TOrigin extends string & keyof TValues,
  TChange,
> {
  /** Accessible name of the form, and title of the list of wrong fields. */
  title: string;
  schema: TSchema;
  /** The settings in use, from the query that `save` invalidates. */
  values: TValues;
  /** Who set and locked each setting that has a default; `{}` when none has. */
  origins: Readonly<Record<TOrigin, SettingOrigin>>;
  /** The mutation; its request names the fields as `values` does. "Use the default" sends `null` for each origin. */
  save: SettingsSave<TChange>;
  /** The request, when it is not the values as the schema returns them. */
  toChange?: (values: output<TSchema>) => TChange;
  /** Whose settings these are: "Use the default" shows when they set one. @defaultValue `'Tenant'` */
  level?: 'Tenant' | 'Platform';
  /** The user may only look: no buttons. @defaultValue `false` */
  isReadOnly?: boolean;
  /** Prefix: `<testId>-problem`, `<testId>-save`, `<testId>-default`. */
  testId: string;
  children: (form: SettingsFormApi<TValues, TOrigin>) => ReactNode;
}

/**
 * The form of a settings section: the failed save and the wrong fields, Save after a change, "Use the default", no
 * buttons when every setting is locked, and a question before leaving with unsaved changes. The section adds its fields.
 */
export function SettingsForm<
  TValues extends object,
  TSchema extends $ZodType<unknown, TValues>,
  TOrigin extends string & keyof TValues,
  TChange,
>({
  title,
  schema,
  values,
  origins,
  save,
  toChange = (valid) => valid as TChange,
  level = 'Tenant',
  isReadOnly = false,
  testId,
  children,
}: SettingsFormProps<TValues, TSchema, TOrigin, TChange>) {
  const text = useShell().messages.settings;
  const form = useSchemaForm({
    schema,
    defaultValues: values,
    error: save.error,
    onSubmit: (valid) => {
      change(toChange(valid));
    },
  });
  // The saved settings are loaded again before `onSuccess`: they are the new original values.
  const change = (request: TChange) => {
    save.mutate(request, {
      onSuccess: () => {
        form.api.reset();
      },
    });
  };
  const resetToDefault = () => {
    const defaults = Object.fromEntries(Object.keys(origins).map((name) => [name, null]));
    change({ ...values, ...defaults } as TChange);
  };
  const all = Object.values<SettingOrigin>(origins);
  const isLocked = all.length > 0 && all.every(({ lockedBy }) => lockedBy !== null);
  const settingsForm = useMemo(() => ({ ...form, origins }), [form, origins]);

  return (
    <SchemaForm of={form} title={title} problemsTitle={title} testId={testId}>
      {children(settingsForm)}
      {isReadOnly || isLocked ? null : (
        <Stack direction="row" gap="sm" wrap>
          <form.api.Subscribe selector={(state) => state}>
            {() => (
              <Button
                type="submit"
                isDisabled={!canSave(form.api)}
                isPending={save.isPending}
                testId={`${testId}-save`}
              >
                {text.save}
              </Button>
            )}
          </form.api.Subscribe>
          {all.some(({ setIn }) => setIn === level) ? (
            <Button
              variant="secondary"
              isDisabled={save.isPending}
              onPress={resetToDefault}
              testId={`${testId}-default`}
            >
              {text.useDefault}
            </Button>
          ) : null}
        </Stack>
      )}
      <UnsavedChangesGuard form={form.api} />
    </SchemaForm>
  );
}
