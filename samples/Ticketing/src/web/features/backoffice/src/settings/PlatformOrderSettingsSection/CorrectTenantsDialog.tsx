import { useTranslation } from '@moderato-dev/i18n';
import { Button, Dialog, Spinner, Text } from '@moderato-dev/ui-contracts/components';
import { useQuery } from '@tanstack/react-query';
import type * as Model from '@ticketing/api/reservations';
import { countTenantsToCorrectQuery } from '@ticketing/api/reservations';

interface Props {
  /** The change that some organisations no longer fit. */
  planned: Model.ChangePlatformOrderSettingsRequest;
  onChoose: (correction: Model.OrderSettingsCorrection) => void;
  onClose: () => void;
}

export function CorrectTenantsDialog({ planned, onChoose, onClose }: Props) {
  const { t } = useTranslation('backoffice');
  const highest = planned.highestMaxSeatsPerOrder ?? 0;
  const { data } = useQuery(
    countTenantsToCorrectQuery({
      highestMaxSeatsPerOrder: highest,
      ...(planned.maxSeatsPerOrder ? { maxSeatsPerOrder: planned.maxSeatsPerOrder } : {}),
    }),
  );
  return (
    <Dialog
      isOpen
      onOpenChange={(isOpen) => {
        if (!isOpen) {
          onClose();
        }
      }}
      title={t('settings.orders.correct')}
      role="alertdialog"
      testId="correct-tenants"
      actions={
        <>
          <Button variant="secondary" onPress={onClose} testId="correct-cancel">
            {t('settings.cancel')}
          </Button>
          <Button
            variant="secondary"
            onPress={() => {
              onChoose('Reset');
            }}
            testId="correct-reset"
          >
            {t('settings.orders.correctReset')}
          </Button>
          <Button
            onPress={() => {
              onChoose('Nearest');
            }}
            testId="correct-nearest"
          >
            {t('settings.orders.correctNearest', { max: highest })}
          </Button>
        </>
      }
    >
      {data ? (
        <Text>{t('settings.orders.toCorrect', { count: data.tenants, max: highest })}</Text>
      ) : (
        <Spinner label={t('settings.loading')} />
      )}
    </Dialog>
  );
}
