import { useListSearch } from '@moderato-dev/shell';
import { ApplicationsScreen } from '../../components/ApplicationsScreen.js';
import { applicationsRoute } from '../../routes.js';

export function ApplicationsPage() {
  return <ApplicationsScreen reach="tenant" list={useListSearch(applicationsRoute)} />;
}
