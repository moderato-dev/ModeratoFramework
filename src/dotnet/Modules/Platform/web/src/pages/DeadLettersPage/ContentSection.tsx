import { useTranslation } from '@moderato-dev/i18n';
import { Stack, Text } from '@moderato-dev/ui-contracts/components';
import { useQuery } from '@tanstack/react-query';
import type { DeadLetterListItem } from '../../api/generated/platform/index.js';
import { readDeadLetterContent } from '../../queries.js';

/** Mounting it reads the content: the API records every view in the audit. */
export function ContentSection({ item }: { item: DeadLetterListItem }) {
  const { t } = useTranslation('platform');
  const { data } = useQuery({
    ...readDeadLetterContent({ kind: item.kind, id: item.id }),
    staleTime: 0,
    gcTime: 0,
    // Every read is an audit record: a returning operator did not ask for another one.
    refetchOnWindowFocus: false,
    refetchOnReconnect: false,
  });
  return (
    <Stack gap="md">
      <Text tone="muted">{t('content.audited')}</Text>
      {data ? (
        <>
          <Text weight="bold">{t('content.error')}</Text>
          <Text testId="content-error">{data.error}</Text>
          <Text weight="bold">{t('content.body')}</Text>
          <Text testId="content-body">{data.body}</Text>
        </>
      ) : null}
    </Stack>
  );
}
