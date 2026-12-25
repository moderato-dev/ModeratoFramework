import type { ShellKey } from './en.js';

export const nl: Record<ShellKey, string> = {
  loading: 'Laden…',
  'error.title': 'Er ging iets mis',
  'error.retry': 'Opnieuw proberen',
  'error.reference': 'Referentie: {traceId}',
  'error.network': 'De server is niet bereikbaar. Controleer je verbinding.',
  'error.server': 'De server kon de aanvraag niet verwerken. Probeer het later opnieuw.',
  'error.forbidden': 'Je hebt hier geen toegang toe.',
  'error.notFound': 'Dit item bestaat niet (meer).',
  'error.unexpected': 'Er is een onverwachte fout opgetreden.',
  'error.invalid':
    'Een deel van de gegevens werd niet aanvaard. Controleer het formulier en probeer opnieuw.',
  'error.conflict':
    'Dit is gewijzigd sinds je het opende. Laad de pagina opnieuw en probeer het nog eens.',
  'error.tooManyRequests': 'Te veel aanvragen. Wacht even en probeer het opnieuw.',
  'error.tooManyRequestsSeconds':
    'Te veel aanvragen. Wacht {count} seconden en probeer het opnieuw.',
  'error.tooManyRequestsMinutes':
    'Te veel aanvragen. Wacht {count} minuten en probeer het opnieuw.',
  'unsavedChanges.title': 'Weggaan zonder te bewaren?',
  'unsavedChanges.body': 'Je wijzigingen gaan verloren.',
  'unsavedChanges.stay': 'Blijven',
  'unsavedChanges.leave': 'Weggaan',
  'pageNotFound.title': 'Pagina niet gevonden',
  'pageNotFound.body': 'Dit adres bestaat niet.',
  'pageNotFound.home': 'Naar de startpagina',
  'colorScheme.label': 'Kleurenschema',
  'colorScheme.system': 'Systeem',
  'colorScheme.light': 'Licht',
  'colorScheme.dark': 'Donker',
  'sessionExpired.title': 'Je bent afgemeld',
  'sessionExpired.body':
    'Meld je opnieuw aan om verder te gaan. Je pagina blijft open, dus je kunt daarna je wijzigingen bewaren.',
  'sessionExpired.signIn': 'Aanmelden',
  'noTenant.title': 'Je hoort nog niet bij een organisatie',
  'noTenant.body':
    'Vraag de beheerder van je organisatie om je toe te voegen, of open het adres van je organisatie.',
  'noTenant.signOut': 'Afmelden',
  'units.tenant': 'Organisatie',
  'units.archived': 'Gearchiveerd',
  'newVersion.title': 'Er is een nieuwe versie beschikbaar',
  'newVersion.body': 'Bewaar je werk en vernieuw dan de pagina.',
  'newVersion.missingPage':
    'Deze pagina is vervangen door de nieuwe versie. Vernieuw om ze te openen.',
  'newVersion.refresh': 'Vernieuwen',
  'outOfDate.title': 'Deze pagina is verouderd',
  'outOfDate.body': 'Kopieer je werk en vernieuw de pagina.',
  'environment.body': 'Omgeving: {name}',
  'unsupported.title': 'Deze browser wordt niet ondersteund',
  'unsupported.body': 'Gebruik een recente versie van een van deze browsers:',
};
