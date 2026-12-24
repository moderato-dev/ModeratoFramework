import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { FormProblem } from '@moderato-dev/shell';
import { Button, Stack, Text } from '@moderato-dev/ui-contracts/components';
import type * as Model from '@ticketing/api/reservations';
import { getOrderQuery, removeDiscountCodeMutation } from '@ticketing/api/reservations';

interface Props {
  orderId: string;
  discount: NonNullable<Model.OrderResponse['discount']>;
}

export function AppliedDiscountSection({ orderId, discount }: Props) {
  const { t } = useTranslation('booking');
  const remove = useApiMutation(removeDiscountCodeMutation(orderId), {
    invalidates: [getOrderQuery(orderId).queryKey],
  });
  return (
    <Stack>
      <FormProblem error={remove.error} />
      <Stack direction="row" align="center">
        <Text>
          {t('code.applied', { code: discount.code ?? '', percentage: discount.percentage })}
        </Text>
        <Button
          size="sm"
          variant="secondary"
          isPending={remove.isPending}
          testId="remove-code"
          onPress={() => {
            remove.mutate({});
          }}
        >
          {t('code.remove')}
        </Button>
      </Stack>
    </Stack>
  );
}
