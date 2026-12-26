import { useRouteParams } from '@moderato-dev/shell';
import { templateTextRoute } from '../../routes.js';
import { TemplateTextScreen } from './TemplateTextScreen.js';

export function TemplateTextPage() {
  return <TemplateTextScreen reach="tenant" {...useRouteParams(templateTextRoute)} />;
}
