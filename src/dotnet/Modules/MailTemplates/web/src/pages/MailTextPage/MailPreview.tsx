import { useTranslation } from '@moderato-dev/i18n';
import { DescriptionList, Tabs, TextField } from '@moderato-dev/ui-contracts/components';
import { HtmlPreview } from '@moderato-dev/ui-markdown-contracts/components';
import type { MailPreviewResponse } from '../../api/generated/mail-templates/index.js';

export function MailPreview({ mail }: { mail: MailPreviewResponse }) {
  const { t } = useTranslation('mail-templates');
  return (
    <>
      <DescriptionList
        testId="preview-subject"
        items={[{ term: t('subject'), description: mail.subject }]}
      />
      <Tabs
        aria-label={t('preview')}
        tabs={[
          {
            id: 'html',
            label: t('preview.html'),
            content: (
              <HtmlPreview title={t('preview.title')} html={mail.html} testId="preview-html" />
            ),
          },
          {
            id: 'text',
            label: t('preview.text'),
            content: (
              <TextField
                name="previewText"
                label={t('preview.text')}
                value={mail.text}
                onChange={() => undefined}
                rows={16}
                isReadOnly
                testId="preview-text"
              />
            ),
          },
        ]}
      />
    </>
  );
}
