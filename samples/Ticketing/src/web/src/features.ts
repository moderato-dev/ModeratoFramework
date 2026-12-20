import type { NamespaceDefinition } from '@moderato-dev/i18n';
import { backofficeFeature, backofficeMessages } from '@ticketing/features-backoffice';
import { bookingFeature, bookingMessages } from '@ticketing/features-booking';
import { catalogFeature, catalogMessages } from '@ticketing/features-catalog';
import { homeFeature } from './home.js';

/** Every feature of the app; the order is the navigation order. */
export const features = [homeFeature, catalogFeature, bookingFeature, backofficeFeature] as const;

/** The i18n namespaces of the features. */
export const featureMessages: NamespaceDefinition[] = [catalogMessages, bookingMessages, backofficeMessages];
