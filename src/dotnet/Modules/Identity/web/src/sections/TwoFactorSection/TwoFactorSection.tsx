import { useTranslation } from '@moderato-dev/i18n';
import { Button, Card, Stack, Text } from '@moderato-dev/ui-contracts/components';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { getOwnTwoFactor } from '../../queries.js';
import { NewRecoveryCodesDialog } from './NewRecoveryCodesDialog.js';
import { SetUpAuthenticatorDialog } from './SetUpAuthenticatorDialog.js';
import { TurnOffDialog } from './TurnOffDialog.js';

const dialogs = {
  setUp: SetUpAuthenticatorDialog,
  recoveryCodes: NewRecoveryCodesDialog,
  turnOff: TurnOffDialog,
};

/** The second step of the signed-in user; nothing for a user without a password of this app. */
export function TwoFactorSection() {
  const { t } = useTranslation('identity');
  const { data: twoFactor } = useQuery(getOwnTwoFactor());
  const [open, setOpen] = useState<keyof typeof dialogs>();
  if (!twoFactor?.isAvailable) {
    return null;
  }

  const { isOn, hasAuthenticator, recoveryCodesLeft } = twoFactor;
  const Opened = open && dialogs[open];
  const button = (name: keyof typeof dialogs, label: string) => (
    <Button
      testId={`two-factor-${name}`}
      onPress={() => {
        setOpen(name);
      }}
    >
      {label}
    </Button>
  );
  return (
    <Card title={t('twoFactor.title')}>
      <Stack gap="md">
        <Text testId="two-factor-state">{t(isOn ? 'twoFactor.on' : 'twoFactor.off')}</Text>
        {isOn && typeof recoveryCodesLeft === 'number' ? (
          <Text testId="recovery-codes-left">
            {t('recoveryCodes.left', { count: recoveryCodesLeft })}
          </Text>
        ) : null}
        <Stack direction="row" gap="sm" wrap>
          {button('setUp', t(hasAuthenticator ? 'authenticator.replace' : 'authenticator.setUp'))}
          {isOn && typeof recoveryCodesLeft === 'number'
            ? button('recoveryCodes', t('recoveryCodes.new'))
            : null}
          {isOn ? button('turnOff', t('twoFactor.turnOff')) : null}
        </Stack>
      </Stack>
      {Opened ? (
        <Opened
          onClose={() => {
            setOpen(undefined);
          }}
        />
      ) : null}
    </Card>
  );
}
