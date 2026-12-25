import { useRouteParams } from '@moderato-dev/shell';
import { mailTextRoute } from '../../routes.js';
import { MailTextScreen } from './MailTextScreen.js';

export function MailTextPage() {
  return <MailTextScreen reach="tenant" {...useRouteParams(mailTextRoute)} />;
}
