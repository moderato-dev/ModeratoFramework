import { useTranslation } from '@moderato-dev/i18n';
import { DescriptionList, TextField } from '@moderato-dev/ui-contracts/components';
import type { TemplatePreviewResponse } from '../../api/generated/notification-templates/index.js';

/** The text with sample values: as the user reads it, without the layout of a channel. */
export function TextPreview({ preview }: { preview: TemplatePreviewResponse }) {
  const { t } = useTranslation('notification-templates');
  return (
    <>
      <DescriptionList
        testId="preview-title"
        items={[{ term: t('title.field'), description: preview.title }]}
      />
      <TextField
        name="previewBody"
        label={t('body')}
        value={preview.body}
        onChange={() => undefined}
        rows={6}
        isReadOnly
        testId="preview-body"
      />
    </>
  );
}
