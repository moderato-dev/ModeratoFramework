import { useTranslation } from '@moderato-dev/i18n';
import { TenantChooser } from '@moderato-dev/module-tenants';
import { defineFeature, rootRoute } from '@moderato-dev/shell';
import { Link, PageHeader, Stack } from '@moderato-dev/ui-contracts/components';
import { createRoute } from '@tanstack/react-router';

function Home() {
  const { t } = useTranslation('app');
  return (
    <TenantChooser>
      <Stack gap="lg">
        <PageHeader title={t('home.title')} description={t('home.body')} />
        <Stack direction="row">
          <Link to="/catalog" variant="standalone">
            {t('home.browse')}
          </Link>
        </Stack>
      </Stack>
    </TenantChooser>
  );
}

const homeRoute = createRoute({ getParentRoute: () => rootRoute, path: '/', component: Home });

export const homeFeature = defineFeature({ id: 'home', routes: [homeRoute] });
