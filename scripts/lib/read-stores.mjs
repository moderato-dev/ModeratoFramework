// The projection rule (#396): a read store may build its item inline when one caller uses it; a second caller makes it a
// named row type mapped in `<Aggregate>Mappings` (dotnet-backend architecture.md, Mapping).

const methods = /\bpublic\s+(?:async\s+)?Task<[^(]*>\s+(\w+)\s*\(/g;
const inlineItem = /\bnew\s+[A-Z]\w*\s*\{/;

/** Inline projections with more than one caller, over the C# files ([path, text]) of one app. */
export function sharedInlineProjections(files) {
  const out = [];
  for (const [path, text] of files.filter(([name]) => /(^|\/)(?!I[A-Z])\w+ReadStore\.cs$/.test(name))) {
    const port = `I${path.match(/(\w+)\.cs$/)[1]}`;
    const found = [...text.matchAll(methods)];
    found.forEach((method, i) => {
      if (!inlineItem.test(text.slice(method.index, found[i + 1]?.index))) return;

      const callers = files.filter(([, source]) =>
        new RegExp(`\\b${port}\\b`).test(source) && new RegExp(`\\.${method[1]}\\(`).test(source));
      if (callers.length > 1) out.push(`${path}: ${method[1]} projects inline for ${callers.length} callers`);
    });
  }
  return out;
}
