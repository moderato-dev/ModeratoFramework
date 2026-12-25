// Reads UI contracts (TypeScript interfaces with TSDoc, formatted by Prettier) and renders the pages made from them (#339, ADR-0060).
// An own small reader instead of the TypeScript compiler: docs-check runs without installed packages. What it cannot read is a problem, never skipped.
import { normalizeEol } from './frontmatter.mjs';

const behaviourTags = ['keyboard', 'a11y', 'behaviour'];
const knownTags = [...behaviourTags, 'defaultValue'];

/** Splits a TSDoc comment into its text and its tags. A tag inside backticks is text. */
function parseDoc(comment) {
  const plain = comment.replace(/^\/\*\*|\*\/$/g, '').replace(/^\s*\* ?/gm, '').replace(/\s+/g, ' ').trim();
  const [text, ...parts] = plain.split(/(?<![`\w])@(\w+)/);
  const tags = [];
  for (let i = 0; i < parts.length; i += 2) tags.push({ name: parts[i], text: parts[i + 1].trim() });
  return { text: text.trim(), tags };
}

const tagTexts = (doc, name) => doc.tags.filter((tag) => tag.name === name && tag.text).map((tag) => tag.text);

/** The end of the string or comment that starts at `at`, else `at`. */
function skipLiteral(text, at) {
  if (text.startsWith('/*', at)) return text.indexOf('*/', at) + 2;
  if (text.startsWith('//', at)) return text.indexOf('\n', at);
  if (!['"', "'", '`'].includes(text[at])) return at;
  let end = at + 1;
  while (end < text.length && text[end] !== text[at]) end += text[end] === '\\' ? 2 : 1;
  return end + 1;
}

/** Index of the first `stop` character outside brackets, strings and comments; the length when there is none. */
function findOutside(text, stop, from = 0) {
  let depth = 0;
  for (let i = from; i < text.length; ) {
    const next = skipLiteral(text, i);
    if (next > i) { i = next; continue; }
    if (depth === 0 && text[i] === stop) return i;
    if ('({['.includes(text[i])) depth++;
    if (')}]'.includes(text[i])) depth--;
    i++;
  }
  return text.length;
}

const oneLine = (type) => type
  .replace(/\/\*[\s\S]*?\*\//g, '').replace(/\s+/g, ' ').trim()
  .replace(/^\| /, '').replace(/; \}/g, ' }').replace(/, \)/g, ')').replace(/\( /g, '(');

/** `Base`, or `Omit<Base, 'a' | 'b'>`; anything else cannot be read. */
function parseBase(text) {
  const [, whole, name, left] = /^(?:(\w+)|Omit<(\w+), ([^>]+)>)$/.exec(oneLine(text)) ?? [];
  if (!whole && !name) return undefined;
  return { name: whole ?? name, omitted: left ? [...left.matchAll(/'([^']+)'/g)].map(([, member]) => member) : [] };
}

const splitBases = (text) => text.split(/,(?![^<]*>)/).map((part) => part.trim()).filter(Boolean);

/** Reads statement after statement: calls `read(doc, rest)`, which returns the length it understood or 0. */
function eachStatement(text, read, onUnreadable) {
  let doc = parseDoc('');
  for (let i = 0; i < text.length; ) {
    if (/\s/.test(text[i])) { i++; continue; }
    const end = text[i] === '/' ? skipLiteral(text, i) : i;
    if (end > i) {
      if (text.startsWith('/**', i)) doc = { ...parseDoc(text.slice(i, end)), start: i };
      i = end;
      continue;
    }
    const length = read(doc, text.slice(i), i);
    if (length === 0) onUnreadable(text.slice(i).split('\n')[0]);
    i += length || findOutside(text, ';', i) - i + 1;
    doc = parseDoc('');
  }
}

/** Every interface and type of one contract file. */
export function parseContract(file, content) {
  const text = normalizeEol(content);
  const types = [];
  const problems = [];
  eachStatement(text, (doc, rest, at) => {
    if (rest.startsWith('import ')) return findOutside(rest, ';') + 1;
    const [head, kind, name] = /^export (interface|type) (\w+)(?:<\w+>)?/.exec(rest) ?? [];
    if (!head) return 0;
    const type = { name, file, doc, members: [], bases: [] };
    const read = kind === 'interface' ? readInterface : readAlias;
    const length = read(type, rest, head.length, problems);
    types.push({ ...type, source: text.slice(doc.start ?? at, at + length) });
    return length;
  }, (line) => problems.push(`${file}: cannot read "${line}"`));
  return { types, problems };
}

function readInterface(type, rest, headLength, problems) {
  const open = rest.indexOf('{', headLength);
  const close = findOutside(rest, '}', open + 1);
  const problem = (line) => problems.push(`${type.file}: ${type.name}: cannot read "${line}"`);
  for (const text of splitBases(rest.slice(headLength, open).replace(/^\s*extends /, ''))) {
    const base = parseBase(text);
    if (base) type.bases.push(base);
    else problem(text);
  }
  eachStatement(rest.slice(open + 1, close), (doc, member) => {
    const [head, quoted, plain, optional] = /^(?:readonly )?(?:'([^']+)'|(\w+))(\?)?:\s/.exec(member) ?? [];
    if (!head) return 0;
    const end = findOutside(member, ';');
    type.members.push({ name: quoted ?? plain, isRequired: !optional, type: oneLine(member.slice(head.length, end)), doc });
    return end + 1;
  }, problem);
  return close + 1;
}

function readAlias(type, rest, headLength) {
  const end = findOutside(rest, ';');
  const value = rest.slice(rest.indexOf('=', headLength) + 1, end);
  const base = /^\s*Omit</.test(value) && parseBase(value);
  if (base) type.bases.push(base);
  return end + 1;
}

/** What is missing in the texts of one type; a component also needs the behaviour tags. */
export function textProblems(type, isComponent) {
  const at = `${type.file}: ${type.name}`;
  const problems = [];
  const describe = (doc, name) => {
    if (!doc.text) problems.push(`${name} has no text`);
    for (const tag of doc.tags) if (!knownTags.includes(tag.name)) problems.push(`${name} has an unknown tag @${tag.name}`);
  };
  describe(type.doc, at);
  for (const member of type.members) describe(member.doc, `${at}.${member.name}`);
  if (isComponent)
    for (const tag of behaviourTags) if (tagTexts(type.doc, tag).length === 0) problems.push(`${at} has no @${tag}`);
  return problems;
}

/** The members of a type, its own first, then the inherited ones that are not left out or declared again. */
function allMembers(type, types) {
  const inherited = type.bases.flatMap(({ name, omitted }) =>
    allMembers(types.get(name), types).filter((member) => !omitted.includes(member.name)));
  const own = new Set(type.members.map((member) => member.name));
  return [...type.members, ...inherited.filter((member) => !own.has(member.name))];
}

export const unknownBases = (type, types) =>
  type.bases.filter(({ name }) => !types.has(name)).map(({ name }) => `${type.file}: ${type.name} extends ${name}, which no contract declares`);

/** The types a reader of the page needs: the others in the contract file, and what the props name, step by step. */
function relatedTypes(component, members, types) {
  const found = new Set([...types.values()].filter((type) => type.file === component.file && type !== component));
  const add = (text) => {
    for (const [name] of text.matchAll(/\b[A-Z]\w*/g)) {
      const type = types.get(name);
      if (!type || type === component || found.has(type)) continue;
      found.add(type);
      add(type.source.replace(/\/\*[\s\S]*?\*\//g, ''));
    }
  };
  for (const member of members) add(member.type);
  for (const type of [...found]) add(type.source.replace(/\/\*[\s\S]*?\*\//g, ''));
  return [...found];
}

/** The end of the JSX element `<name …>` that starts at `at`. */
function elementEnd(text, name, at) {
  let i = at;
  while (text[i] !== '>') {
    const next = skipLiteral(text, i);
    if (next > i) i = next;
    else i = text[i] === '{' ? findOutside(text, '}', i + 1) + 1 : i + 1;
    if (i >= text.length) return text.length;
  }
  if (text[i - 1] === '/') return i + 1;
  const tag = new RegExp(`<${name}(?=[\\s/>])|</${name}>`, 'g');
  tag.lastIndex = i;
  for (let match = tag.exec(text); match; match = tag.exec(text)) {
    if (match[0].startsWith('</')) return tag.lastIndex;
    tag.lastIndex = elementEnd(text, name, match.index);
  }
  return text.length;
}

/** The first uses of a component in its stories: compiled code, so an example never goes stale. */
export function examples(name, stories, max = 2) {
  const text = normalizeEol(stories);
  const start = new RegExp(`<${name}(?=[\\s/>])`, 'g');
  const found = [];
  for (let match = start.exec(text); match && found.length < max; match = start.exec(text)) {
    const end = elementEnd(text, name, match.index);
    const indent = /^ */.exec(text.slice(text.lastIndexOf('\n', match.index) + 1))[0].length;
    const code = text.slice(match.index, end).split('\n').map((line, i) => (i === 0 ? line : line.slice(Math.min(indent, line.search(/\S|$/)))));
    found.push(code.join('\n'));
    start.lastIndex = end;
  }
  return [...new Set(found)];
}

/** Everything the outputs say about one component. */
export function describeComponent({ name, packageName, contract, types, stories }) {
  const members = allMembers(contract, types).map(({ doc, ...member }) => ({
    ...member, text: doc.text, defaultValue: tagTexts(doc, 'defaultValue')[0] ?? '',
  }));
  const isEvent = (member) => /^on[A-Z]/.test(member.name);
  return {
    name,
    packageName,
    file: contract.file,
    text: contract.doc.text,
    keyboard: tagTexts(contract.doc, 'keyboard'),
    a11y: tagTexts(contract.doc, 'a11y'),
    behaviour: tagTexts(contract.doc, 'behaviour'),
    props: members.filter((member) => !isEvent(member)),
    events: members.filter(isEvent),
    types: relatedTypes(contract, members, types).map((type) => type.source),
    examples: examples(name, stories),
  };
}

const cell = (text) => text.replace(/\|/g, '\\|');

function table(title, members) {
  if (members.length === 0) return [];
  const rows = members.map(({ name, isRequired, type, defaultValue, text }) =>
    `|\`${name}\`${isRequired ? ' (required)' : ''}|\`${cell(type)}\`|${cell(defaultValue)}|${cell(text)}|`);
  return [`## ${title}`, `|Name|Type|Default|What|\n|-|-|-|-|\n${rows.join('\n')}`];
}

/** The page of one component (Markdown). */
export function renderPage(component) {
  const { name, packageName, file, text, keyboard, a11y, behaviour, props, events, types } = component;
  const list = [...keyboard.map((line) => `Keyboard: ${line}`), ...a11y.map((line) => `Accessibility: ${line}`), ...behaviour];
  return `${[
    `# ${name}`,
    `<!-- Generated from ${file}: node scripts/component-docs.mjs -->`,
    text,
    `\`\`\`tsx\nimport { ${name} } from '${packageName}/components';\n\n${component.examples.join('\n\n')}\n\`\`\``,
    `## Behaviour`,
    list.map((line) => `- ${line}`).join('\n'),
    ...table('Props', props),
    ...table('Events', events),
    ...(types.length > 0 ? ['## Types', `\`\`\`ts\n${types.join('\n\n')}\n\`\`\``] : []),
  ].join('\n\n')}\n`;
}

const inModule = (packageName) => (packageName === '@moderato-dev/ui-contracts' ? '' : ` (UI module: \`${packageName}\`)`);

/** The catalogue: one line per component, enough to choose one. */
export const renderCatalogue = (components) => `# UI components

<!-- Generated from the contracts: node scripts/component-docs.mjs -->

Choose here, then open the page of that component only: props, events, behaviour, examples. Not in the list: [ui-and-styling.md](ui-and-styling.md), Known gaps. A UI module is installed on its own: same page, UI modules.

${components.map(({ name, text, packageName }) => `- [${name}](components/${name}.md): ${text}${inModule(packageName)}`).join('\n')}
`;

/** The same texts as data, for the docs pages in Storybook. */
export const renderData = (components) => `// Generated from the contracts: node scripts/component-docs.mjs
import type { ComponentDoc } from './contract-docs.js';
import type { ContractName } from './names.js';

export const componentDocs: Record<ContractName, ComponentDoc> = ${JSON.stringify(
  Object.fromEntries(components.map(({ name, text, keyboard, a11y, behaviour, props, events, types }) =>
    [name, { text, keyboard, a11y, behaviour, props, events, types }])), null, 2)};
`;

/** One docs page per component in Storybook. */
export const renderDocsStories = (components) => `// Generated from the contracts: node scripts/component-docs.mjs
import type { Meta, StoryObj } from '@storybook/react-vite';
import { ContractDocs } from './contract-docs.js';

const meta = { title: 'Docs' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

${components.map(({ name }) => `export const ${name}: Story = { render: () => <ContractDocs name="${name}" /> };`).join('\n')}
`;
