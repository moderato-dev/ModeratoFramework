import type { Translation } from '@moderato-dev/i18n';
import type { TemplateBlockOption } from '@moderato-dev/ui-markdown-contracts';

/** The ready blocks of a mail; their colours come from the layout of the app. */
export const mailBlocks = (t: Translation<'mail-templates'>['t']): TemplateBlockOption[] => [
  { label: t('block.button'), text: `::: button\n[${t('block.buttonText')}](https://)\n:::` },
  { label: t('block.box'), text: `::: box\n${t('block.boxText')}\n:::` },
  {
    label: t('block.details'),
    text: `::: details\n| ${t('block.name')} | ${t('block.value')} |\n|-|-|\n| | |\n:::`,
  },
];
