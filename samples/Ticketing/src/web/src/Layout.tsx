import { useTranslation } from '@moderato-dev/i18n';
import { useAuth, useNavigation } from '@moderato-dev/shell';
import { Button, Link, Stack, Text } from '@moderato-dev/ui-contracts';
import type { ReactNode } from 'react';
import { features } from './features.js';

/** Navigation entries are declared by the features as plain strings; the app translates them by route. */
const navigationLabels = {
  '/catalog': 'nav./catalog',
  '/booking/orders': 'nav./booking/orders',
  '/backoffice/halls': 'nav./backoffice/halls',
  '/backoffice/performances': 'nav./backoffice/performances',
  '/backoffice/discount-codes': 'nav./backoffice/discount-codes',
  '/backoffice/payments': 'nav./backoffice/payments',
} as const;

/** The app frame: landmarks, navigation from the features the user may use, the user and tenant, and sign-out. */
export function Layout({ children }: { children: ReactNode }) {
  const { t } = useTranslation('app');
  const { user, logout } = useAuth();
  const navigation = useNavigation(features);
  return (
    <Stack gap="lg">
      <header>
        <Stack direction="row" justify="between" align="center" wrap>
          <nav aria-label={t('navigation')}>
            <Stack direction="row" wrap>
              <Link to="/" variant="standalone">
                {t('appName')}
              </Link>
              {navigation.map((item) => (
                <Link key={item.to} to={item.to} variant="standalone">
                  {item.to in navigationLabels ? t(navigationLabels[item.to as keyof typeof navigationLabels]) : item.label}
                </Link>
              ))}
            </Stack>
          </nav>
          <Stack direction="row" align="center">
            <Text weight="bold">{user.name}</Text>
            {user.tenantId ? <Text tone="muted">{user.tenantId}</Text> : null}
            <Button size="sm" onPress={logout}>
              {t('signOut')}
            </Button>
          </Stack>
        </Stack>
      </header>
      <main>{children}</main>
    </Stack>
  );
}
