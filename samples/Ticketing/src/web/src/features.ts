import type { NamespaceDefinition } from '@moderato-dev/i18n';
import { auditFeature, auditMessages, auditTexts } from '@moderato-dev/module-audit';
import { identityFeature, identityMessages } from '@moderato-dev/module-identity';
import { tenantsFeature, tenantsMessages } from '@moderato-dev/module-tenants';
import { platformSettings, tenantSettings } from '@moderato-dev/shell';
import {
  backofficeFeature,
  backofficeMessages,
  orderSettingsSection,
  platformOrderSettingsSection,
} from '@ticketing/features-backoffice';
import { bookingFeature, bookingMessages } from '@ticketing/features-booking';
import { catalogFeature, catalogMessages } from '@ticketing/features-catalog';
import { homeFeature } from './home.js';

export const features = [
  homeFeature,
  catalogFeature,
  bookingFeature,
  backofficeFeature,
  tenantsFeature,
  identityFeature,
  auditFeature,
  tenantSettings([orderSettingsSection]),
  platformSettings([platformOrderSettingsSection]),
] as const;

export const featureMessages: NamespaceDefinition[] = [
  catalogMessages,
  bookingMessages,
  backofficeMessages,
  tenantsMessages,
  identityMessages,
  auditMessages,
  auditTexts(import.meta.glob('../../*/*.Domain.Shared/locales/*.json', { import: 'default' })),
];
