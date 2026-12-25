import { useTranslation } from '@moderato-dev/i18n';
import type { SelectProps } from '@moderato-dev/ui-contracts';
import { Select } from '@moderato-dev/ui-contracts/components';
import { useQuery } from '@tanstack/react-query';
import { performancesOnSale } from '../../queries.js';

type Props = Omit<SelectProps, 'label' | 'options' | 'placeholder' | 'testId'>;

export function PerformanceSelect(props: Props) {
  const { t } = useTranslation('backoffice');
  const { data } = useQuery({ ...performancesOnSale, throwOnError: false });
  return (
    <Select
      {...props}
      label={t('code.performance')}
      placeholder={t('codes.everyPerformance')}
      options={(data?.items ?? []).map((p) => ({
        value: p.performanceId,
        label: t('code.performance.option', { title: p.title, when: new Date(p.startsAt) }),
      }))}
      testId="code-performance"
    />
  );
}
