import type { TemplateFieldOption } from '@moderato-dev/ui-markdown-contracts';
import type { TemplateTextField } from '../../api/generated/notification-templates/index.js';

/** What the editor offers: every value of the notification, to type between two braces. */
export const fieldOptions = (fields: readonly TemplateTextField[]): TemplateFieldOption[] =>
  fields.map((field) => ({ name: field.name, description: field.type }));
