import { useTranslation } from '@moderato-dev/i18n';
import { PageHeader, Select, Spinner, Stack } from '@moderato-dev/ui-contracts/components';
import { useQuery } from '@tanstack/react-query';
import { useNavigate } from '@tanstack/react-router';
import { languageName } from '../../lib/languageName.js';
import { mailTextPath, mailTextsApi, type Reach } from '../../lib/reach.js';
import { MailTextEditor } from './MailTextEditor.js';
import { MailTextState } from './MailTextState.js';

interface MailTextScreenProps {
  reach: Reach;
  mailType: string;
  language: string;
}

/** The text of one mail in one language: write, try and go back. */
export function MailTextScreen({ reach, mailType, language }: MailTextScreenProps) {
  const { t } = useTranslation('mail-templates');
  const navigate = useNavigate();
  const api = mailTextsApi[reach];
  // Not again on focus: a text that someone else saved would replace what the admin is writing. Saving tells it.
  const { data: text } = useQuery({
    ...api.get(mailType, language),
    refetchOnWindowFocus: false,
    refetchOnReconnect: false,
  });
  if (!text) {
    return <Spinner label={t('loading')} />;
  }
  const list = reach === 'platform' ? t('platform.title') : t('title');
  return (
    <Stack gap="lg">
      <PageHeader
        title={text.name}
        description={text.description}
        breadcrumbs={[{ label: list, to: api.path }, { label: text.name }]}
      />
      <Select
        name="language"
        label={t('language')}
        options={text.languages.map((code) => ({ value: code, label: languageName(code) }))}
        value={language}
        onChange={(value) => {
          if (value) {
            void navigate({ to: mailTextPath(reach, mailType, value) });
          }
        }}
        testId="mail-text-language"
      />
      <MailTextState reach={reach} text={text} />
      <MailTextEditor
        key={`${mailType}:${language}:${String(text.version)}`}
        reach={reach}
        text={text}
      />
    </Stack>
  );
}
