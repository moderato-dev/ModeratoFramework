import { useTranslation } from '@moderato-dev/i18n';
import { defineFeature, rootRoute } from '@moderato-dev/shell';
import { Link, PageHeader, Stack } from '@moderato-dev/ui-contracts';
import { createRoute } from '@tanstack/react-router';

function Home() {
  const { t } = useTranslation('app');
  return (
    <Stack gap="lg">
      <PageHeader title={t('home.title')} description={t('home.body')} />
      <Stack direction="row">
        <Link to="/catalog" variant="standalone">
          {t('home.browse')}
        </Link>
      </Stack>
    </Stack>
  );
}

const homeRoute = createRoute({ getParentRoute: () => rootRoute, path: '/', component: Home });

/** The start page. */
export const homeFeature = defineFeature({ id: 'home', routes: [homeRoute] });
