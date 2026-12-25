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
import type { MailTextListItem } from '../../api/generated/mail-templates/index.js';
import { languageName } from '../../lib/languageName.js';
import { mailTextPath, mailTextsApi, type Reach } from '../../lib/reach.js';

/** Every mail of the app with its goal, and in which languages its text was changed. */
export function MailTextsScreen({ reach }: { reach: Reach }) {
  const { t, i18n } = useTranslation('mail-templates');
  const { data } = useQuery(mailTextsApi[reach].list());
  const languages = data?.languages ?? [];
  const language = languages.find((code) => code === i18n.language) ?? languages[0] ?? 'en';
  const columns: TableColumn<MailTextListItem>[] = [
    {
      id: 'name',
      header: t('column.mail'),
      isRowHeader: true,
      cell: (mail) => (
        <Stack direction="row" gap="sm" align="center" wrap>
          <Link to={mailTextPath(reach, mail.mailType, language)} testId={`mail-${mail.mailType}`}>
            {mail.name}
          </Link>
          {mail.canEdit ? null : <Badge>{t('readOnly')}</Badge>}
        </Stack>
      ),
    },
    {
      id: 'description',
      header: t('column.description'),
      cell: (mail) => <Text tone="muted">{mail.description}</Text>,
    },
    {
      id: 'changed',
      header: t('column.changed'),
      cell: (mail) => mail.changedLanguages.map(languageName).join(', '),
    },
  ];
  return (
    <Stack gap="lg">
      <PageHeader
        title={reach === 'platform' ? t('platform.title') : t('title')}
        description={reach === 'platform' ? t('platform.description') : t('description')}
      />
      <Table
        testId="mail-texts"
        caption={t('title')}
        columns={columns}
        rows={data?.mails ?? []}
        isLoading={!data}
        getRowId={(mail) => mail.mailType}
        selectionMode="none"
        emptyState={<EmptyState title={t('empty')} />}
      />
    </Stack>
  );
}
