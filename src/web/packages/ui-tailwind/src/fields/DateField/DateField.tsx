import { parseDate, type CalendarDate } from '@internationalized/date';
import type { DateFieldProps } from '@moderato-dev/ui-contracts';
import { DatePickerField } from './DatePickerField.js';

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

/** The value is an ISO date; the time zone plays no part. */
export function DateField({ value, onChange, minValue, maxValue, ...field }: DateFieldProps) {
  return (
    <DatePickerField<CalendarDate>
      {...field}
      value={toDate(value)}
      onChange={(date) => {
        onChange(date ? date.toString() : null);
      }}
      minValue={toDate(minValue)}
      maxValue={toDate(maxValue)}
    />
  );
}
