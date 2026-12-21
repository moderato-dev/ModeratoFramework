import { appLanguages } from '@moderato-dev/i18n/node';
import browserslist from 'browserslist';
import { getUserAgentRegex } from 'browserslist-useragent-regexp';
import type { Plugin } from 'vite';
import { shellLocales, type ShellKey } from '../locales/index.js';

export interface BrowserSupportOptions {
  /** A browserslist query. Default: the app's `browserslist` (package.json or `.browserslistrc`), else `defaults`. */
  browsers?: string | readonly string[];
}

/** Display names of the browserslist ids; another id shows as itself. */
const browserNames: Readonly<Record<string, string>> = {
  chrome: 'Chrome',
  edge: 'Edge',
  firefox: 'Firefox',
  safari: 'Safari',
  opera: 'Opera',
  samsung: 'Samsung Internet',
  ios_saf: 'Safari on iOS',
  and_chr: 'Chrome for Android',
  and_ff: 'Firefox for Android',
};

const escapeHtml = (text: string) =>
  text.replace(
    /[&<>"]/g,
    (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' })[c] ?? c,
  );

const compareVersions = (a: string, b: string) => {
  const [x, y] = [a.split('.').map(Number), b.split('.').map(Number)];
  for (let i = 0; i < Math.max(x.length, y.length); i++) {
    const d = (x[i] ?? 0) - (y[i] ?? 0);
    if (d !== 0) {
      return d;
    }
  }
  return 0;
};

/** `chrome 120`, `chrome 121`, `ios_saf 17.6-17.7` → `Chrome 120+`, `Safari on iOS 17.6+`. */
export function supportedBrowsers(query: string | readonly string[], path: string): string[] {
  const oldest = new Map<string, string>();
  for (const entry of browserslist(query, { path })) {
    const [id = '', range = ''] = entry.split(' ');
    const version = range.split('-')[0] ?? range;
    const known = oldest.get(id);
    if (!known || compareVersions(version, known) < 0) {
      oldest.set(id, version);
    }
  }
  return [...oldest].map(([id, version]) => `${browserNames[id] ?? id} ${version}+`);
}

/** ES5, for any browser: a user agent outside the list (or a browser that cannot run the check) goes to the unsupported page. */
export function browserCheckScript(pattern: RegExp, unsupportedUrl: string): string {
  return `(function () {
  var supported;
  try {
    supported = new RegExp(${JSON.stringify(pattern.source)}).test(navigator.userAgent);
  } catch (e) {
    supported = false;
  }
  if (!supported) location.replace(${JSON.stringify(unsupportedUrl)});
})();
`;
}

function unsupportedPage(languages: readonly string[], browsers: readonly string[]): string {
  const locales: Partial<Record<string, Record<ShellKey, string>>> = shellLocales;
  const texts = (language: string) => locales[language.split('-')[0] ?? ''] ?? shellLocales.en;
  const sections = languages.map((language) => {
    const t = texts(language);
    return `<section lang="${escapeHtml(language)}"><h1>${escapeHtml(t['unsupported.title'])}</h1><p>${escapeHtml(t['unsupported.body'])}</p></section>`;
  });
  const list = browsers.map((b) => `<li>${escapeHtml(b)}</li>`).join('');
  return `<!doctype html>
<html lang="${escapeHtml(languages[0] ?? 'en')}">
<head><meta charset="UTF-8"><meta name="viewport" content="width=device-width, initial-scale=1.0"><title>${escapeHtml(texts(languages[0] ?? 'en')['unsupported.title'])}</title></head>
<body>${sections.join('')}<ul>${list}</ul></body>
</html>
`;
}

/**
 * Blocks a browser the app does not support, explicitly (ADR-0052). One source: the app's `browserslist`; the build target
 * (`browserslistToEsbuild()`) comes from the same list. Emits `/browser-check.js` (a user-agent pattern), `/unsupported.js`
 * (`nomodule`: a browser without modern JavaScript) and `/unsupported.html` (the supported browsers, in every app language),
 * and puts both scripts first in `<head>`. Files, not inline scripts: the host's CSP allows `script-src 'self'` only.
 */
export function moderatoBrowserSupport(options: BrowserSupportOptions = {}): Plugin {
  let files = new Map<string, string>();
  let base = '/';
  return {
    name: 'moderato-browser-support',
    configResolved(config) {
      base = config.base;
      const query =
        options.browsers ?? browserslist.loadConfig({ path: config.root }) ?? 'defaults';
      const browsers = typeof query === 'string' ? [query] : [...query];
      const unsupportedUrl = `${base}unsupported.html`;
      files = new Map([
        [
          'browser-check.js',
          browserCheckScript(
            getUserAgentRegex({ browsers, allowHigherVersions: true, path: config.root }),
            unsupportedUrl,
          ),
        ],
        ['unsupported.js', `location.replace('${unsupportedUrl}');\n`],
        [
          'unsupported.html',
          unsupportedPage(appLanguages(config.root), supportedBrowsers(browsers, config.root)),
        ],
      ]);
    },
    configureServer(server) {
      server.middlewares.use((request, response, next) => {
        const file = files.get((request.url ?? '').split('?')[0]?.slice(base.length) ?? '');
        if (file === undefined) {
          next();
          return;
        }
        const type = request.url?.endsWith('.html') ? 'text/html' : 'text/javascript';
        response.setHeader('Content-Type', `${type}; charset=utf-8`);
        response.end(file);
      });
    },
    transformIndexHtml: () => [
      { tag: 'script', attrs: { src: `${base}browser-check.js` }, injectTo: 'head-prepend' },
      {
        tag: 'script',
        attrs: { nomodule: true, src: `${base}unsupported.js` },
        injectTo: 'head-prepend',
      },
    ],
    generateBundle() {
      for (const [fileName, source] of files) {
        this.emitFile({ type: 'asset', fileName, source });
      }
    },
  };
}
