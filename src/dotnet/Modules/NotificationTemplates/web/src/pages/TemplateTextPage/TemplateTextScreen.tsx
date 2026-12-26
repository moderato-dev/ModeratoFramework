import { useTranslation } from '@moderato-dev/i18n';
import { PageHeader, Select, Spinner, Stack } from '@moderato-dev/ui-contracts/components';
import { useQuery } from '@tanstack/react-query';
import { useNavigate } from '@tanstack/react-router';
import { channelName } from '../../lib/channelName.js';
import { languageName } from '../../lib/languageName.js';
import { templateTextPath, templateTextsApi, type Reach } from '../../lib/reach.js';
import { TemplateTextEditor } from './TemplateTextEditor.js';
import { TemplateTextState } from './TemplateTextState.js';

interface TemplateTextScreenProps {
  reach: Reach;
  typeKey: string;
  channel: string;
  language: string;
}

/** The text of one notification in one channel and language: write, try and go back. */
export function TemplateTextScreen({ reach, typeKey, channel, language }: TemplateTextScreenProps) {
  const { t } = useTranslation('notification-templates');
  const navigate = useNavigate();
  const api = templateTextsApi[reach];
  // Not again on focus: a text that someone else saved would replace what the admin is writing. Saving tells it.
  const { data: text } = useQuery({
    ...api.get(typeKey, channel, language),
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
      <Stack direction="row" gap="md" wrap>
        <Select
          name="channel"
          label={t('channel')}
          options={text.channels.map((code) => ({ value: code, label: channelName(t, code) }))}
          value={channel}
          onChange={(value) => {
            if (value) {
              void navigate({ to: templateTextPath(reach, typeKey, value, language) });
            }
          }}
          testId="template-text-channel"
        />
        <Select
          name="language"
          label={t('language')}
          options={text.languages.map((code) => ({ value: code, label: languageName(code) }))}
          value={language}
          onChange={(value) => {
            if (value) {
              void navigate({ to: templateTextPath(reach, typeKey, channel, value) });
            }
          }}
          testId="template-text-language"
        />
      </Stack>
      <TemplateTextState reach={reach} text={text} />
      <TemplateTextEditor
        key={`${typeKey}:${channel}:${language}:${String(text.version)}`}
        reach={reach}
        text={text}
      />
    </Stack>
  );
}
