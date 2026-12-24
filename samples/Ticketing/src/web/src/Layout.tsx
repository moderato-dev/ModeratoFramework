import { useTranslation } from '@moderato-dev/i18n';
import { TenantSwitcher } from '@moderato-dev/module-tenants';
import { useAuth, useNavigation } from '@moderato-dev/shell';
import { Button, Link, Stack, Text } from '@moderato-dev/ui-contracts/components';
import type { ReactNode } from 'react';
import { features } from './features.js';

const navigationLabels = {
  '/catalog': 'nav./catalog',
  '/booking/orders': 'nav./booking/orders',
  '/backoffice/halls': 'nav./backoffice/halls',
  '/backoffice/performances': 'nav./backoffice/performances',
  '/backoffice/discount-codes': 'nav./backoffice/discount-codes',
  '/backoffice/payments': 'nav./backoffice/payments',
} as const;

export function Layout({ children }: { children: ReactNode }) {
  const { t } = useTranslation('app');
  const { user, logout } = useAuth();
  const navigation = useNavigation(features);
  return (
    <Stack gap="lg">
      <header>
        <Stack direction="row" justify="between" align="center" wrap>
          <nav aria-label={t('navigation')} data-testid="navigation">
            <Stack direction="row" wrap>
              <Link to="/" variant="standalone">
                {t('appName')}
              </Link>
              {navigation.map((item) => (
                <Link
                  key={item.to}
                  to={item.to}
                  variant="standalone"
                  testId={`nav${item.to.replaceAll('/', '-')}`}
                >
                  {item.to in navigationLabels
                    ? t(navigationLabels[item.to as keyof typeof navigationLabels])
                    : item.label}
                </Link>
              ))}
            </Stack>
          </nav>
          <Stack direction="row" align="center" wrap>
            <TenantSwitcher />
            <Text weight="bold" testId="user-name">
              {user.name}
            </Text>
            {user.tenantSlug ? (
              <Text tone="muted" testId="user-tenant">
                {user.tenantSlug}
              </Text>
            ) : null}
            <Button size="sm" onPress={logout} testId="sign-out">
              {t('signOut')}
            </Button>
          </Stack>
        </Stack>
      </header>
      <main>{children}</main>
    </Stack>
  );
}
