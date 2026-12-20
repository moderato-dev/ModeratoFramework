import { parseDate, type CalendarDate } from '@internationalized/date';
import {
  useUiEnvironment,
  type CheckboxProps,
  type ComboboxProps,
  type DateFieldProps,
  type FieldProps,
  type NumberFieldProps,
  type RadioGroupProps,
  type SelectProps,
  type SwitchProps,
  type TextFieldProps,
} from '@moderato-dev/ui-contracts';
import { useEffect, useRef } from 'react';
import {
  Button as AriaButton,
  Calendar,
  CalendarCell,
  CalendarGrid,
  ComboBox,
  DateInput,
  DatePicker,
  DateSegment,
  Dialog as AriaDialog,
  FieldError,
  Group,
  Heading as AriaHeading,
  Input,
  Label,
  ListBox,
  ListBoxItem,
  NumberField as AriaNumberField,
  Popover as AriaPopover,
  Text as AriaText,
} from 'react-aria-components';
import styles from './fields.module.css';
import { cx, FieldHelp, fieldStyles as f, LabelText, useFieldIds } from './shared.js';

/** Native `<input>`/`<textarea>`: native validation attributes for assistive technology; errors rendered here. */
export function TextField(props: TextFieldProps) {
  const {
    name,
    label,
    description,
    error,
    isRequired,
    isDisabled,
    isReadOnly,
    value,
    onChange,
    onBlur,
    testId,
    rows,
    type = 'text',
    ...native
  } = props;
  const ids = useFieldIds(name, description, error);
  const common = {
    id: ids.id,
    name,
    value,
    required: isRequired,
    disabled: isDisabled,
    readOnly: isReadOnly,
    'aria-invalid': error ? true : undefined,
    'aria-describedby': ids.describedBy,
    'data-testid': testId,
    onBlur,
    minLength: native.minLength,
    maxLength: native.maxLength,
    placeholder: native.placeholder,
    autoComplete: native.autoComplete,
  } as const;
  return (
    <div className={f.field}>
      <label htmlFor={ids.id} className={f['field__label']}>
        <LabelText label={label} isRequired={isRequired} />
      </label>
      {rows ? (
        <textarea
          {...common}
          rows={rows}
          className={cx(f['field__control'], styles.textarea)}
          onChange={(e) => {
            onChange(e.target.value);
          }}
        />
      ) : (
        <input
          {...common}
          type={type}
          pattern={native.pattern}
          inputMode={native.inputMode}
          className={f['field__control']}
          onChange={(e) => {
            onChange(e.target.value);
          }}
        />
      )}
      <FieldHelp ids={ids} description={description} error={error} />
    </div>
  );
}

/** React Aria NumberField: locale-aware parsing and formatting (`1.234,5` in nl), increment keys. */
export function NumberField({
  name,
  label,
  description,
  error,
  isRequired,
  isDisabled,
  isReadOnly,
  value,
  onChange,
  onBlur,
  minValue,
  maxValue,
  step,
  formatOptions,
  testId,
}: NumberFieldProps) {
  const ids = useFieldIds(name, description, error);
  return (
    <AriaNumberField
      className={f.field}
      name={name}
      value={value ?? Number.NaN}
      onChange={(next) => {
        onChange(Number.isNaN(next) ? null : next);
      }}
      {...(onBlur ? { onBlur } : {})}
      {...(minValue === undefined ? {} : { minValue })}
      {...(maxValue === undefined ? {} : { maxValue })}
      {...(step === undefined ? {} : { step })}
      {...(formatOptions ? { formatOptions } : {})}
      isRequired={isRequired ?? false}
      isDisabled={isDisabled ?? false}
      isReadOnly={isReadOnly ?? false}
      isInvalid={Boolean(error)}
      validationBehavior="aria"
    >
      <Label className={f['field__label']}>
        <LabelText label={label} isRequired={isRequired} />
      </Label>
      <Input id={ids.id} className={f['field__control']} data-testid={testId} />
      {description ? (
        <AriaText slot="description" className={f['field__description']}>
          {description}
        </AriaText>
      ) : null}
      <FieldError className={f['field__error']}>{error}</FieldError>
    </AriaNumberField>
  );
}

/** Native `<select>`. */
export function Select({
  name,
  label,
  description,
  error,
  isRequired,
  isDisabled,
  value,
  onChange,
  onBlur,
  options,
  placeholder,
  testId,
}: SelectProps) {
  const ids = useFieldIds(name, description, error);
  return (
    <div className={f.field}>
      <label htmlFor={ids.id} className={f['field__label']}>
        <LabelText label={label} isRequired={isRequired} />
      </label>
      <select
        id={ids.id}
        name={name}
        className={cx(f['field__control'], styles.select)}
        value={value ?? ''}
        required={isRequired}
        disabled={isDisabled}
        aria-invalid={error ? true : undefined}
        aria-describedby={ids.describedBy}
        data-testid={testId}
        onBlur={onBlur}
        onChange={(e) => {
          onChange(e.target.value === '' ? null : e.target.value);
        }}
      >
        {placeholder !== undefined || value === null ? <option value="">{placeholder ?? ''}</option> : null}
        {options.map((o) => (
          <option key={o.value} value={o.value} disabled={o.isDisabled}>
            {o.label}
          </option>
        ))}
      </select>
      <FieldHelp ids={ids} description={description} error={error} />
    </div>
  );
}

function CheckLike({ role, props }: { role?: 'switch'; props: CheckboxProps }) {
  const {
    name,
    label,
    description,
    error,
    isRequired,
    isDisabled,
    isSelected,
    onChange,
    onBlur,
    isIndeterminate,
    testId,
  } = props;
  const ids = useFieldIds(name, description, error);
  const ref = useRef<HTMLInputElement>(null);
  useEffect(() => {
    if (ref.current) ref.current.indeterminate = Boolean(isIndeterminate);
  }, [isIndeterminate]);
  return (
    <div className={styles.check}>
      <input
        ref={ref}
        id={ids.id}
        name={name}
        type="checkbox"
        role={role}
        className={role === 'switch' ? styles.switch : styles['check__input']}
        checked={isSelected}
        required={isRequired}
        disabled={isDisabled}
        aria-invalid={error ? true : undefined}
        aria-describedby={ids.describedBy}
        data-testid={testId}
        onBlur={onBlur}
        onChange={(e) => {
          onChange(e.target.checked);
        }}
      />
      <div className={styles['check__text']}>
        <label htmlFor={ids.id} className={f['field__label']}>
          <LabelText label={label} isRequired={isRequired} />
        </label>
        <FieldHelp ids={ids} description={description} error={error} />
      </div>
    </div>
  );
}

/** Native checkbox (`indeterminate` via the DOM property). */
export function Checkbox(props: CheckboxProps) {
  return <CheckLike props={props} />;
}

/** Native checkbox with `role="switch"`: on/off that applies immediately. */
export function Switch(props: SwitchProps) {
  return <CheckLike role="switch" props={props} />;
}

/** Native radios (arrow keys, one tab stop) in a labelled `role="radiogroup"`, which carries aria-invalid/required. */
export function RadioGroup({
  name,
  label,
  description,
  error,
  isRequired,
  isDisabled,
  value,
  onChange,
  onBlur,
  options,
  orientation = 'vertical',
  testId,
}: RadioGroupProps) {
  const ids = useFieldIds(name, description, error);
  const labelId = `${ids.id}-label`;
  return (
    <div
      id={ids.id}
      className={styles['radio-group']}
      role="radiogroup"
      aria-labelledby={labelId}
      aria-required={isRequired ? true : undefined}
      aria-invalid={error ? true : undefined}
      aria-describedby={ids.describedBy}
      aria-disabled={isDisabled ? true : undefined}
      data-testid={testId}
      tabIndex={-1}
    >
      <span id={labelId} className={f['field__label']}>
        <LabelText label={label} isRequired={isRequired} />
      </span>
      <div
        className={cx(
          styles['radio-group__options'],
          orientation === 'horizontal' && styles['radio-group__options--horizontal'],
        )}
      >
        {options.map((o) => (
          <div key={o.value} className={styles.check}>
            <input
              id={`${ids.id}-${o.value}`}
              type="radio"
              name={name}
              value={o.value}
              className={styles['check__input']}
              checked={value === o.value}
              disabled={isDisabled === true || o.isDisabled === true}
              onBlur={onBlur}
              onChange={() => {
                onChange(o.value);
              }}
            />
            <label htmlFor={`${ids.id}-${o.value}`}>{o.label}</label>
          </div>
        ))}
      </div>
      <FieldHelp ids={ids} description={description} error={error} />
    </div>
  );
}

const toDate = (value: string | null | undefined): CalendarDate | null => {
  if (!value) return null;
  try {
    return parseDate(value);
  } catch {
    return null;
  }
};

/** React Aria DatePicker: segmented, locale-aware date entry + calendar popover; value is an ISO date. */
export function DateField({
  name,
  label,
  description,
  error,
  isRequired,
  isDisabled,
  isReadOnly,
  value,
  onChange,
  onBlur,
  minValue,
  maxValue,
  testId,
}: DateFieldProps) {
  const { messages } = useUiEnvironment();
  const ids = useFieldIds(name, description, error);
  const min = toDate(minValue);
  const max = toDate(maxValue);
  return (
    <DatePicker
      className={f.field}
      name={name}
      value={toDate(value)}
      onChange={(date) => {
        onChange(date ? date.toString() : null);
      }}
      {...(onBlur ? { onBlur } : {})}
      {...(min ? { minValue: min } : {})}
      {...(max ? { maxValue: max } : {})}
      isRequired={isRequired ?? false}
      isDisabled={isDisabled ?? false}
      isReadOnly={isReadOnly ?? false}
      isInvalid={Boolean(error)}
      validationBehavior="aria"
      data-testid={testId}
    >
      <Label className={f['field__label']}>
        <LabelText label={label} isRequired={isRequired} />
      </Label>
      <Group className={styles.group} id={ids.id}>
        <DateInput className={styles['date-input']}>
          {(segment) => <DateSegment segment={segment} className={styles['date-segment']} />}
        </DateInput>
        <AriaButton className={styles['group__button']} aria-label={messages.date.pickDate}>
          <span aria-hidden="true">▾</span>
        </AriaButton>
      </Group>
      {description ? (
        <AriaText slot="description" className={f['field__description']}>
          {description}
        </AriaText>
      ) : null}
      <FieldError className={f['field__error']}>{error}</FieldError>
      <AriaPopover className={styles.popover}>
        <AriaDialog aria-label={label}>
          <Calendar className={styles.calendar}>
            <header className={styles['calendar__header']}>
              <AriaButton slot="previous" className={styles['group__button']}>
                ‹
              </AriaButton>
              <AriaHeading className={styles['calendar__heading']} />
              <AriaButton slot="next" className={styles['group__button']}>
                ›
              </AriaButton>
            </header>
            <CalendarGrid>{(date) => <CalendarCell date={date} className={styles['calendar__cell']} />}</CalendarGrid>
          </Calendar>
        </AriaDialog>
      </AriaPopover>
    </DatePicker>
  );
}

/** React Aria ComboBox: filtering, keyboard, `aria-activedescendant`; search server-side via `onInputChange`. */
export function Combobox({
  name,
  label,
  description,
  error,
  isRequired,
  isDisabled,
  isReadOnly,
  items,
  selectedId,
  onSelectionChange,
  inputValue,
  onInputChange,
  isLoading,
  emptyText,
  onBlur,
  testId,
}: ComboboxProps) {
  const { messages } = useUiEnvironment();
  const ids = useFieldIds(name, description, error);
  return (
    <ComboBox
      className={f.field}
      name={name}
      items={items}
      value={selectedId}
      onChange={(key) => {
        onSelectionChange(key === null ? null : String(key));
      }}
      {...(inputValue === undefined ? {} : { inputValue })}
      {...(onInputChange ? { onInputChange } : {})}
      {...(onBlur ? { onBlur } : {})}
      isRequired={isRequired ?? false}
      isDisabled={isDisabled ?? false}
      isReadOnly={isReadOnly ?? false}
      isInvalid={Boolean(error)}
      validationBehavior="aria"
      menuTrigger="focus"
      allowsEmptyCollection
    >
      <Label className={f['field__label']}>
        <LabelText label={label} isRequired={isRequired} />
      </Label>
      <Group className={styles.group} data-invalid={error ? true : undefined}>
        <Input id={ids.id} className={styles['group__input']} data-testid={testId} />
        <AriaButton className={styles['group__button']} aria-label={messages.combobox.showSuggestions}>
          <span aria-hidden="true">▾</span>
        </AriaButton>
      </Group>
      {description ? (
        <AriaText slot="description" className={f['field__description']}>
          {description}
        </AriaText>
      ) : null}
      <FieldError className={f['field__error']}>{error}</FieldError>
      <AriaPopover className={styles.popover}>
        <ListBox
          className={styles.listbox}
          renderEmptyState={() => (
            <div className={styles.empty}>{isLoading ? messages.combobox.loading : emptyText}</div>
          )}
        >
          {(item: ComboboxProps['items'][number]) => (
            <ListBoxItem id={item.id} textValue={item.label} className={styles.option}>
              <span>{item.label}</span>
              {item.description ? <span className={styles['option__description']}>{item.description}</span> : null}
            </ListBoxItem>
          )}
        </ListBox>
      </AriaPopover>
    </ComboBox>
  );
}

/** Label, help and error wiring for a custom control (render prop receives the ARIA attributes). */
export function Field({ name, label, description, error, isRequired, children, testId }: FieldProps) {
  const ids = useFieldIds(name, description, error);
  return (
    <div className={f.field} data-testid={testId}>
      <label htmlFor={ids.id} className={f['field__label']}>
        <LabelText label={label} isRequired={isRequired} />
      </label>
      {children({
        id: ids.id,
        name,
        ...(ids.describedBy ? { 'aria-describedby': ids.describedBy } : {}),
        ...(error ? { 'aria-invalid': true as const } : {}),
        ...(isRequired ? { 'aria-required': true as const } : {}),
      })}
      <FieldHelp ids={ids} description={description} error={error} />
    </div>
  );
}
