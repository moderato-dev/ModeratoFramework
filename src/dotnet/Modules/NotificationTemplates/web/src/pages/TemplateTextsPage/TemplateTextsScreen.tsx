import { useTranslation } from '@moderato-dev/i18n';
import type { TableColumn } from '@moderato-dev/ui-contracts';
import {
  Badge,
  EmptyState,
  Link,
  PageHeader,
  Stack,
  Table,
  Text,
} from '@moderato-dev/ui-contracts/components';
import { useQuery } from '@tanstack/react-query';
import type { TemplateTextListItem } from '../../api/generated/notification-templates/index.js';
import { channelName } from '../../lib/channelName.js';
import { languageName } from '../../lib/languageName.js';
import { templateTextPath, templateTextsApi, type Reach } from '../../lib/reach.js';

/** Every notification of the app with its goal, and per channel the languages in which its text was changed. */
export function TemplateTextsScreen({ reach }: { reach: Reach }) {
  const { t, i18n } = useTranslation('notification-templates');
  const { data } = useQuery(templateTextsApi[reach].list());
  const languages = data?.languages ?? [];
  const language = languages.find((code) => code === i18n.language) ?? languages[0] ?? 'en';
  const columns: TableColumn<TemplateTextListItem>[] = [
    {
      id: 'name',
      header: t('column.type'),
      isRowHeader: true,
      cell: (type) => (
        <Stack direction="row" gap="sm" align="center" wrap>
          <Text>{type.name}</Text>
          {type.canEdit ? null : <Badge>{t('readOnly')}</Badge>}
        </Stack>
      ),
    },
    {
      id: 'description',
      header: t('column.description'),
      cell: (type) => <Text tone="muted">{type.description}</Text>,
    },
    {
      id: 'channels',
      header: t('column.channels'),
      cell: (type) => (
        <Stack gap="xs">
          {type.channels.map(({ channel, changedLanguages }) => (
            <Stack key={channel} direction="row" gap="sm" align="center" wrap>
              <Link
                to={templateTextPath(reach, type.typeKey, channel, language)}
                testId={`text-${type.typeKey}-${channel}`}
              >
                {channelName(t, channel)}
              </Link>
              {changedLanguages.length > 0 ? (
                <Text tone="muted">{changedLanguages.map(languageName).join(', ')}</Text>
              ) : null}
            </Stack>
          ))}
        </Stack>
      ),
    },
  ];
  return (
    <Stack gap="lg">
      <PageHeader
        title={reach === 'platform' ? t('platform.title') : t('title')}
        description={reach === 'platform' ? t('platform.description') : t('description')}
      />
      <Table
        testId="template-texts"
        caption={t('title')}
        columns={columns}
        rows={data?.types ?? []}
        isLoading={!data}
        getRowId={(type) => type.typeKey}
        selectionMode="none"
        emptyState={<EmptyState title={t('empty')} />}
      />
    </Stack>
  );
}
