import { resolve } from 'node:path';
import type { Plugin } from 'vite';
import {
  resolveLocaleProject,
  writeMessageTypes,
  type LocaleProject,
  type LocaleProjectOptions,
} from './node/project.js';

// Array.isArray narrows a readonly array to any[]; this guard keeps the element type.
const isList = (
  options: LocaleProjectOptions | readonly LocaleProjectOptions[],
): options is readonly LocaleProjectOptions[] => Array.isArray(options);

/**
 * Emits `messages.gen.ts` (typed keys + ICU parameters) from the base language file at build start and whenever the
 * base file changes in dev. An invalid base message fails the build. Default: `src/locales/en.json` of the Vite root.
 */
export function moderatoI18n(options: LocaleProjectOptions | readonly LocaleProjectOptions[] = {}): Plugin {
  const list = isList(options) ? options : [options];
  let projects: LocaleProject[] = [];
  return {
    name: 'moderato-i18n',
    configResolved(config) {
      projects = list.map((o) => resolveLocaleProject({ ...o, cwd: o.cwd ?? config.root }));
    },
    buildStart() {
      for (const project of projects) {
        writeMessageTypes(project);
        this.addWatchFile(project.baseFile);
      }
    },
    configureServer(server) {
      server.watcher.on('change', (file) => {
        const project = projects.find((p) => resolve(p.baseFile) === resolve(file));
        if (!project) return;
        try {
          if (writeMessageTypes(project)) server.config.logger.info(`moderato-i18n: ${project.out} updated`);
        } catch (e) {
          server.config.logger.error(`moderato-i18n: ${e instanceof Error ? e.message : String(e)}`);
        }
      });
    },
  };
}
