import type { FeatureNames } from '../names.js';

export function locales(n: FeatureNames): Record<string, Record<string, string>> {
  const en = {
    title: n.title,
    '@title': 'Page title and navigation label.',
    description: `All ${n.title.toLowerCase()} you have access to.`,
    'column.name': 'Name',
    count: '{count, plural, =0 {No items} one {# item} other {# items}}',
    '@count': 'Number of results; count is the total over all pages.',
    'empty.title': 'Nothing here yet',
  };
  return {
    en,
    nl: {
      title: n.title,
      description: `Alle ${n.title.toLowerCase()} waartoe je toegang hebt.`,
      'column.name': 'Naam',
      count: '{count, plural, =0 {Geen items} one {# item} other {# items}}',
      'empty.title': 'Nog niets hier',
    },
    fr: {
      title: n.title,
      description: `Tous les ${n.title.toLowerCase()} auxquels vous avez accès.`,
      'column.name': 'Nom',
      count: '{count, plural, =0 {Aucun élément} one {# élément} other {# éléments}}',
      'empty.title': 'Rien pour l’instant',
    },
    de: {
      title: n.title,
      description: `Alle ${n.title.toLowerCase()}, auf die Sie Zugriff haben.`,
      'column.name': 'Name',
      count: '{count, plural, =0 {Keine Einträge} one {# Eintrag} other {# Einträge}}',
      'empty.title': 'Noch nichts vorhanden',
    },
  };
}
