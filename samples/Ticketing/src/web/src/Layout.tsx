import { useTranslation } from '@moderato-dev/i18n';
import { TenantSwitcher } from '@moderato-dev/module-tenants';
import { UnitBreadcrumb, useAuth, useNavigation } from '@moderato-dev/shell';
import { AppFrame, Button, Link, Text } from '@moderato-dev/ui-contracts/components';
import type { ReactNode } from 'react';
import { features } from './features.js';

const navigationLabels = {
  '/catalog': 'nav./catalog',
  '/booking/orders': 'nav./booking/orders',
  '/backoffice/halls': 'nav./backoffice/halls',
  '/backoffice/performances': 'nav./backoffice/performances',
  '/backoffice/discount-codes': 'nav./backoffice/discount-codes',
  '/backoffice/payments': 'nav./backoffice/payments',
  '/applications': 'nav./applications',
  '/platform-applications': 'nav./platform-applications',
  '/audit': 'nav./audit',
  '/admin': 'nav./admin',
  '/settings': 'nav./settings',
  '/platform-settings': 'nav./platform-settings',
} as const;

export function Layout({ children }: { children: ReactNode }) {
  const { t } = useTranslation('app');
  const { user, logout } = useAuth();
  const navigation = useNavigation(features);
  return (
    <AppFrame
      navigationLabel={t('navigation')}
      navigation={
        <>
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
        </>
      }
      actions={
        <>
          <UnitBreadcrumb kinds={{ venue: t('unit.venue') }} />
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
        </>
      }
    >
      {children}
    </AppFrame>
  );
}
