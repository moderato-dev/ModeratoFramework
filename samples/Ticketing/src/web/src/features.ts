import type { NamespaceDefinition } from '@moderato-dev/i18n';
import { tenantsFeature, tenantsMessages } from '@moderato-dev/module-tenants';
import { backofficeFeature, backofficeMessages } from '@ticketing/features-backoffice';
import { bookingFeature, bookingMessages } from '@ticketing/features-booking';
import { catalogFeature, catalogMessages } from '@ticketing/features-catalog';
import { homeFeature } from './home.js';

export const features = [
  homeFeature,
  catalogFeature,
  bookingFeature,
  backofficeFeature,
  tenantsFeature,
] as const;

export const featureMessages: NamespaceDefinition[] = [
  catalogMessages,
  bookingMessages,
  backofficeMessages,
  tenantsMessages,
];
