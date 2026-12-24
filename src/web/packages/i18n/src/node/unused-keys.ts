import { readdirSync, readFileSync, statSync } from 'node:fs';
import { extname, join } from 'node:path';

function sourceFiles(dir: string): string[] {
  return readdirSync(dir).flatMap((name) => {
    const path = join(dir, name);
    if (statSync(path).isDirectory()) {
      return name === 'node_modules' || name === 'dist' ? [] : sourceFiles(path);
    }
    return ['.ts', '.tsx', '.js', '.jsx'].includes(extname(name)) && !name.endsWith('.gen.ts')
      ? [path]
      : [];
  });
}

/** The keys no source file mentions. */
export function unusedKeys(keys: readonly string[], sources: string): string[] {
  const text = sourceFiles(sources)
    .map((f) => readFileSync(f, 'utf8'))
    .join('\n');
  // t(`state.${s}`): a t() call with a dotted template-literal prefix marks every key starting with it as used.
  const prefixes = [...text.matchAll(/\bt\(\s*`([\w.-]*\.)\$\{/g)].map((m) => m[1] ?? '');
  return keys.filter((key) => {
    const escaped = key.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
    return (
      !prefixes.some((prefix) => key.startsWith(prefix)) &&
      !new RegExp(`['"\`]${escaped}['"\`]`).test(text)
    );
  });
}
