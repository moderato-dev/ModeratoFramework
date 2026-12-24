import { useTranslation } from '@moderato-dev/i18n';
import { Button, Stack } from '@moderato-dev/ui-contracts/components';
import type { SignInMethod } from '../flow.js';

const windowsScheme = 'windows';

export interface SignInMethodsProps {
  methods: readonly SignInMethod[];
  onChoose: (url: string) => void;
}

/** One button for each provider. */
export function SignInMethods({ methods, onChoose }: SignInMethodsProps) {
  const { t } = useTranslation('account');
  const label = ({ name, displayName }: SignInMethod) => {
    if (name === windowsScheme) {
      return t('method.windows');
    }
    return displayName === null ? t('method.unnamed') : t('method.named', { name: displayName });
  };
  return (
    <Stack gap="sm">
      {methods.map((method) => (
        <Button
          key={method.name}
          testId={`sign-in-${method.name}`}
          onPress={() => {
            onChoose(method.url);
          }}
        >
          {label(method)}
        </Button>
      ))}
    </Stack>
  );
}
