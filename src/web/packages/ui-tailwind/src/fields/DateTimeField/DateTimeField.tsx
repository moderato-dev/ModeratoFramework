import { getLocalTimeZone, now, parseAbsolute, type ZonedDateTime } from '@internationalized/date';
import type { DateTimeFieldProps } from '@moderato-dev/ui-contracts';
import { DatePickerField } from '../DateField/DatePickerField.js';

const toZoned = (value: string | null | undefined, zone: string): ZonedDateTime | null => {
  if (!value) {
    return null;
  }
  try {
    return parseAbsolute(value, zone);
  } catch {
    return null;
  }
};

/** The value is an ISO instant, shown in the time zone of the browser. */
export function DateTimeField({
  value,
  onChange,
  minValue,
  maxValue,
  ...field
}: DateTimeFieldProps) {
  const zone = getLocalTimeZone();
  return (
    <DatePickerField<ZonedDateTime>
      {...field}
      value={toZoned(value, zone)}
      onChange={(date) => {
        onChange(date ? date.toAbsoluteString() : null);
      }}
      minValue={toZoned(minValue, zone)}
      maxValue={toZoned(maxValue, zone)}
      time={{
        granularity: 'minute',
        hideTimeZone: true,
        // Gives an empty field its zone, and midnight for a day chosen in the calendar.
        placeholderValue: now(zone).set({ hour: 0, minute: 0, second: 0, millisecond: 0 }),
      }}
    />
  );
}
