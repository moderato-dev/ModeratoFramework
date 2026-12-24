import { createCssVariablesTheme, createHighlighterCore } from 'shiki/core';
import { createJavaScriptRegexEngine } from 'shiki/engine/javascript';
import type { LoadLanguage } from './languages.js';

export type TokenKind = 'keyword' | 'string' | 'constant' | 'comment' | 'function' | 'punctuation';

export interface Token {
  content: string;
  /** Which colour; none: the colour of the text. */
  kind: TokenKind | undefined;
}

const theme = 'css-variables';
const highlighter = createHighlighterCore({
  themes: [createCssVariablesTheme({ name: theme })],
  langs: [],
  engine: createJavaScriptRegexEngine(),
});

// The first line also compiles the grammar: past the default 500 ms a slow computer gets the rest of it without colours.
const limits = { tokenizeTimeLimit: 5_000, tokenizeMaxLineLength: 2_000 };

const kinds: Record<string, TokenKind> = {
  'token-keyword': 'keyword',
  'token-string': 'string',
  'token-string-expression': 'string',
  'token-constant': 'constant',
  'token-comment': 'comment',
  'token-function': 'function',
  'token-parameter': 'function',
  'token-punctuation': 'punctuation',
};
const kindOf = (color = '') => kinds[/^var\(--shiki-([\w-]+)\)$/.exec(color)?.[1] ?? ''];

/** The lines of the code, each in coloured parts. */
export async function highlight(code: string, load: LoadLanguage): Promise<Token[][]> {
  const [shiki, { default: grammars }] = await Promise.all([highlighter, load()]);
  await shiki.loadLanguage(grammars);
  const lang = grammars.at(-1)?.name ?? 'text';
  return shiki
    .codeToTokensBase(code, { lang, theme, ...limits })
    .map((line) => line.map(({ content, color }) => ({ content, kind: kindOf(color) })));
}
