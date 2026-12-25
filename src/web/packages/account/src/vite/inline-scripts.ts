import { createHash } from 'node:crypto';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';

type BundleFile = { type: 'chunk'; code: string } | { type: 'asset'; source: string | Uint8Array };

const scriptWithSource = /<script\b([^>]*?)\ssrc="\/?([^"]+)"([^>]*)>\s*<\/script>/g;
const inlineScript = /<script\b[^>]*>([\s\S]*?)<\/script>/g;

function codeOf(file: BundleFile | undefined, publicFile: string): string {
  if (file) {
    return file.type === 'chunk' ? file.code : Buffer.from(file.source).toString('utf8');
  }
  return readFileSync(publicFile, 'utf8');
}

/** Puts the code of every script of the page in the page: from the bundle, else from the public folder. */
export function inlineScripts(
  html: string,
  bundle: Readonly<Record<string, BundleFile>>,
  publicDir: string,
): string {
  return html.replace(scriptWithSource, (_tag, before: string, path: string, after: string) => {
    if (/^(\/|[a-z]+:)/i.test(path)) {
      throw new Error(`The sign-in page loads no code from elsewhere (ADR-0069): ${path}`);
    }
    const code = codeOf(bundle[path], join(publicDir, path))
      .replace(/<(\/script|!--)/gi, String.raw`<\$1`) // the only texts that end or change a script element
      .trim();
    return `<script${before}${after.replace(/\scrossorigin\b/, '')}>${code}</script>`;
  });
}

/** `sha256-…` of every inline script, as `script-src` of a content security policy takes it. */
export const scriptHashes = (html: string): string[] =>
  [...html.matchAll(inlineScript)].map(
    ([, code = '']) => `sha256-${createHash('sha256').update(code).digest('base64')}`,
  );
