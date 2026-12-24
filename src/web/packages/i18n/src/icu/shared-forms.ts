import { TYPE, type MessageFormatElement } from '@formatjs/icu-messageformat-parser';

export type ParameterFormat = 'number' | 'date' | 'time';

const formatOf: Partial<Record<TYPE, ParameterFormat>> = {
  [TYPE.number]: 'number',
  [TYPE.plural]: 'number',
  [TYPE.date]: 'date',
  [TYPE.time]: 'time',
};

function optionsOf(element: MessageFormatElement): MessageFormatElement[][] {
  return element.type === TYPE.plural || element.type === TYPE.select
    ? Object.values(element.options).map((option) => option.value)
    : [];
}

/** The placeholders a message uses as a number, date or time, with that format. */
export function parameterFormats(
  message: MessageFormatElement[],
  formats = new Map<string, ParameterFormat>(),
): Map<string, ParameterFormat> {
  for (const element of message) {
    const format = formatOf[element.type];
    if (format && 'value' in element && !formats.has(element.value)) {
      formats.set(element.value, format);
    }
    for (const option of optionsOf(element)) {
      parameterFormats(option, formats);
    }
  }
  return formats;
}

/** The placeholders written without a format (`{n}`). */
export function bareParameters(
  message: MessageFormatElement[],
  names = new Set<string>(),
): Set<string> {
  for (const element of message) {
    if (element.type === TYPE.argument) {
      names.add(element.value);
    }
    for (const option of optionsOf(element)) {
      bareParameters(option, names);
    }
  }
  return names;
}

/** Whether a `#` stands directly in a `select` inside a `plural`: text for FormatJS, the number for the backend. */
export function hasPoundInSelect(
  message: MessageFormatElement[],
  isInPlural = false,
  isInSelect = false,
): boolean {
  return message.some((element) => {
    if (element.type === TYPE.literal) {
      return isInPlural && isInSelect && element.value.includes('#');
    }
    const isSelect = element.type === TYPE.select;
    return optionsOf(element).some((option) =>
      hasPoundInSelect(option, isInPlural || !isSelect, isSelect),
    );
  });
}
