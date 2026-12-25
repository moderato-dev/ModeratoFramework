import { useTranslation } from '@moderato-dev/i18n';
import { Button, Dialog } from '@moderato-dev/ui-contracts/components';
import type { DeadLetterListItem } from '../../api/generated/platform/index.js';
import { ContentSection } from './ContentSection.js';

/** Opening it reads the content: the API records every view in the audit. */
export function ContentDialog({
  item,
  onClose,
}: {
  item: DeadLetterListItem | null;
  onClose: () => void;
}) {
  const { t } = useTranslation('platform');
  return (
    <Dialog
      isOpen={item !== null}
      onOpenChange={(isOpen) => {
        if (!isOpen) {
          onClose();
        }
      }}
      title={t('content.title', { type: item?.type ?? '' })}
      actions={
        <Button testId="content-close" onPress={onClose}>
          {t('content.close')}
        </Button>
      }
    >
      {item ? <ContentSection item={item} /> : null}
    </Dialog>
  );
}
