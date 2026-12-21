import { resolve } from 'node:path';
import type { Plugin } from 'vite';
import {
  appLanguages,
  resolveLocaleProject,
  writeMessageTypes,
  type LocaleProject,
  type LocaleProjectOptions,
} from './node/project.js';

/** "Turn on JavaScript" per language; a language without a text gets the English one. */
const noscriptTexts: Readonly<Record<string, string>> = {
  nl: 'Zet JavaScript aan om deze app te gebruiken.',
};
const noscriptEnglish = 'Turn on JavaScript to use this app.';

/** The `<noscript>` content: one line per app language, as the page has no language before the app runs. */
const noscriptLines = (languages: readonly string[]): string =>
  languages
    .map(
      (language) =>
        `<p lang="${language}">${noscriptTexts[language.split('-')[0] ?? ''] ?? noscriptEnglish}</p>`,
    )
    .join('');

// Array.isArray narrows a readonly array to any[]; this guard keeps the element type.
const isList = (
  options: LocaleProjectOptions | readonly LocaleProjectOptions[],
): options is readonly LocaleProjectOptions[] => Array.isArray(options);

/**
 * Emits `messages.gen.ts` (typed keys + ICU parameters) from the base language file at build start and whenever the
 * base file changes in dev. An invalid base message fails the build. Default: `src/locales/en.json` of the Vite root.
 * Adds a `<noscript>` "turn on JavaScript" to `index.html`, one line per language of the app's `languages.json`.
 */
export function moderatoI18n(
  options: LocaleProjectOptions | readonly LocaleProjectOptions[] = {},
): Plugin {
  const list = isList(options) ? options : [options];
  let projects: LocaleProject[] = [];
  let languages: string[] = [];
  return {
    name: 'moderato-i18n',
    configResolved(config) {
      projects = list.map((o) => resolveLocaleProject({ ...o, cwd: o.cwd ?? config.root }));
      languages = appLanguages(config.root);
    },
    transformIndexHtml: () => [
      { tag: 'noscript', injectTo: 'body-prepend', children: noscriptLines(languages) },
    ],
    buildStart() {
      for (const project of projects) {
        writeMessageTypes(project);
        this.addWatchFile(project.baseFile);
      }
    },
    configureServer(server) {
      server.watcher.on('change', (file) => {
        const project = projects.find((p) => resolve(p.baseFile) === resolve(file));
        if (!project) {
          return;
        }
        try {
          if (writeMessageTypes(project)) {
            server.config.logger.info(`moderato-i18n: ${project.out} updated`);
          }
        } catch (e) {
          server.config.logger.error(
            `moderato-i18n: ${e instanceof Error ? e.message : String(e)}`,
          );
        }
      });
    },
  };
}
