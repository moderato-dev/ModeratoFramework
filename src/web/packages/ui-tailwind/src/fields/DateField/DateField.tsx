import { parseDate, type CalendarDate } from '@internationalized/date';
import { useUiEnvironment, type DateFieldProps } from '@moderato-dev/ui-contracts';
import {
  Button as AriaButton,
  Calendar,
  CalendarCell,
  CalendarGrid,
  DateInput,
  DatePicker,
  DateSegment,
  Dialog as AriaDialog,
  FieldError,
  Group,
  Heading as AriaHeading,
  Label,
  Popover as AriaPopover,
  Text as AriaText,
} from 'react-aria-components';
import styles from '../fields.module.css';
import { LabelText } from '../../shared/LabelText.js';
import { fieldStyles as f, useFieldIds } from '../../shared/shared.js';

const toDate = (value: string | null | undefined): CalendarDate | null => {
  if (!value) {
    return null;
  }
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
            <CalendarGrid>
              {(date) => <CalendarCell date={date} className={styles['calendar__cell']} />}
            </CalendarGrid>
          </Calendar>
        </AriaDialog>
      </AriaPopover>
    </DatePicker>
  );
}
