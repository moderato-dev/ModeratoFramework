import { readFileSync } from 'node:fs';
import { afterEach, describe, expect, it } from 'vitest';

const read = (path: string) => readFileSync(new URL(path, import.meta.url), 'utf8');
/** Runs the file as the browser does: a classic script element. */
const runScript = () => {
  const script = document.createElement('script');
  script.textContent = read('../public/color-scheme.js');
  document.head.append(script);
  script.remove();
};

afterEach(() => {
  localStorage.clear();
  delete document.documentElement.dataset.colorScheme;
});

describe('The colour scheme before the first paint', () => {
  it('is loaded by index.html in <head>, as a same-origin file before the app', () => {
    const head = read('../index.html').split('</head>')[0];
    expect(head).toContain('<script src="/color-scheme.js"></script>');
  });

  it('puts the remembered pick on <html>', () => {
    localStorage.setItem('moderato.colorScheme', 'dark');
    runScript();
    expect(document.documentElement.dataset.colorScheme).toBe('dark');
  });

  it('leaves the system scheme without a pick', () => {
    localStorage.setItem('moderato.colorScheme', 'sepia');
    runScript();
    expect(document.documentElement.dataset.colorScheme).toBeUndefined();
  });
});
