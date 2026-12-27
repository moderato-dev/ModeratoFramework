import type { NamespaceDefinition } from '@moderato-dev/i18n';
import { auditFeature, auditMessages, auditTexts } from '@moderato-dev/module-audit';
import {
  applicationsAdminPart,
  applicationsFeature,
  applicationsMessages,
  connectedApplicationsSection,
  mcpClientsSettingsSection,
  platformApplicationsFeature,
  platformMcpClientsSettingsSection,
} from '@moderato-dev/module-authorization-server';
import {
  accountPage,
  identityFeature,
  identityMessages,
  rolesAdminPart,
  signInRequirementsSettingsSection,
  usersAdminPart,
} from '@moderato-dev/module-identity';
import {
  organisationSettingsSection,
  tenantsFeature,
  tenantsMessages,
} from '@moderato-dev/module-tenants';
import { adminArea, platformSettings, tenantSettings } from '@moderato-dev/shell';
import {
  backofficeFeature,
  backofficeMessages,
  orderSettingsSection,
  platformOrderSettingsSection,
  venueAdminPart,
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
  platformApplicationsFeature,
  identityFeature,
  applicationsFeature,
  accountPage([connectedApplicationsSection]),
  auditFeature,
  tenantSettings([
    organisationSettingsSection,
    orderSettingsSection,
    mcpClientsSettingsSection,
    signInRequirementsSettingsSection,
  ]),
  // One place for the admin of an organisation: the screens above, by what the admin may open.
  adminArea([
    usersAdminPart,
    rolesAdminPart,
    applicationsAdminPart,
    venueAdminPart, // the settings of one venue: only behind a venue's address
    {
      id: 'settings',
      label: 'Settings',
      labelKey: 'admin.settings.title',
      namespace: 'app',
      description: {
        label: 'Name, contact and orders of the organisation.',
        labelKey: 'admin.settings.description',
      },
      to: '/settings',
      permission: (granted) =>
        granted.has('tenants.profile.read') ||
        granted.has('reservations.settings.manage-tenant') ||
        granted.has('authorization-server.settings.manage-tenant') ||
        granted.has('bff.settings.manage-tenant'),
    },
  ]),
  platformSettings([platformOrderSettingsSection, platformMcpClientsSettingsSection]),
] as const;

export const featureMessages: NamespaceDefinition[] = [
  catalogMessages,
  bookingMessages,
  backofficeMessages,
  tenantsMessages,
  identityMessages,
  applicationsMessages,
  auditMessages,
  auditTexts(import.meta.glob('../../../*/*.Domain.Shared/locales/*.json', { import: 'default' })),
];
