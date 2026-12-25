import { useEffect, useState } from 'react';
import type { Token } from './highlight.js';
import { languageOf } from './languages.js';

interface Highlighted {
  code: string;
  language: string;
  lines: Token[][];
}

/** The code in coloured parts, once the highlighter and the language are loaded; nothing before that or when it is not known. */
export function useHighlight(code: string, language: string): Token[][] | undefined {
  const [highlighted, setHighlighted] = useState<Highlighted>();

  useEffect(() => {
    const load = languageOf(language);
    if (!load) {
      return;
    }
    let isCurrent = true;
    void import('./highlight.js')
      .then(({ highlight }) => highlight(code, load))
      .then((lines) => {
        if (isCurrent) {
          setHighlighted({ code, language, lines });
        }
      })
      .catch(() => undefined); // not loaded (offline, a new deploy): the code stays plain
    return () => {
      isCurrent = false;
    };
  }, [code, language]);

  const isSame = highlighted?.code === code && highlighted.language === language;
  return isSame ? highlighted.lines : undefined;
}
