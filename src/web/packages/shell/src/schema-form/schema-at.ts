import type { $ZodType } from 'zod/v4/core';

interface Def {
  shape?: Record<string, $ZodType | undefined>;
  element?: $ZodType;
  valueType?: $ZodType;
  innerType?: $ZodType;
}

/** The schema of one field by its name in the form (`zones[1].name`); `undefined` when the schema does not name it. */
export function schemaAt(schema: $ZodType, name: string): $ZodType | undefined {
  const parts = name.split(/[.[\]]/).filter(Boolean);
  return parts.reduce<$ZodType | undefined>((at, part) => at && childOf(at, part), schema);
}

function childOf(schema: $ZodType, part: string): $ZodType | undefined {
  const { shape, element, valueType, innerType } = schema._zod.def as Def;
  return shape?.[part] ?? element ?? valueType ?? (innerType && childOf(innerType, part));
}
