export type Json = Record<string, unknown>;

const isObject = (value: unknown): value is Json =>
  typeof value === 'object' && value !== null && !Array.isArray(value);

const standardMethods = [
  'get',
  'put',
  'post',
  'delete',
  'options',
  'head',
  'patch',
  'trace',
  'query',
];

/** The document with only the operations tagged with one of `tags` (paths left without an operation are dropped). */
export function filterByTags(document: Json, tags: readonly string[]): Json {
  if (!isObject(document.paths)) {
    return document;
  }
  const wanted = new Set(tags);
  const keep = (operation: unknown) =>
    isObject(operation) &&
    Array.isArray(operation.tags) &&
    operation.tags.some((t) => wanted.has(String(t)));
  const paths: Json = {};
  for (const [path, item] of Object.entries(document.paths)) {
    if (!isObject(item)) {
      continue;
    }
    const kept: Json = {};
    for (const [key, value] of Object.entries(item)) {
      if (!standardMethods.includes(key) || keep(value)) {
        kept[key] = value;
      }
    }
    if (standardMethods.some((m) => m in kept)) {
      paths[path] = kept;
    }
  }
  return pruneComponents({ ...document, paths });
}

/** Whether any operation of the document carries one of `tags`. */
export const hasTaggedOperations = (document: Json, tags: readonly string[]): boolean => {
  const { paths } = filterByTags(document, tags);
  return isObject(paths) && Object.keys(paths).length > 0;
};

const folderOf = (tag: string) =>
  tag
    .replace(
      /(?<=[a-z])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])|(?<=[A-Za-z])(?=\d)|(?<=\d)(?=[A-Za-z])/g,
      '-',
    )
    .toLowerCase();

/**
 * Each operation's tags as the folder of its module: `OAuth2Clients` → `o-auth-2-clients`, as the host routes it and
 * `pnpm gen:feature` imports it (orval would write `oauth2-clients`).
 */
export function withFolderTags(document: Json): Json {
  if (!isObject(document.paths)) {
    return document;
  }
  const retagged = (operation: unknown) =>
    isObject(operation) && Array.isArray(operation.tags)
      ? { ...operation, tags: operation.tags.map((tag) => folderOf(String(tag))) }
      : operation;
  const paths = Object.fromEntries(
    Object.entries(document.paths).map(([path, item]) => [
      path,
      isObject(item)
        ? Object.fromEntries(Object.entries(item).map(([key, value]) => [key, retagged(value)]))
        : item,
    ]),
  );
  return { ...document, paths };
}

// RFC 6901: percent-decoding first, then `~1` and `~0`.
function componentKey(ref: string): string | undefined {
  if (!ref.startsWith('#/components/')) {
    return undefined;
  }
  try {
    return ref
      .slice('#/components/'.length)
      .split('/')
      .map((part) => decodeURIComponent(part).replace(/~1/g, '/').replace(/~0/g, '~'))
      .join('\u0000');
  } catch {
    return undefined;
  }
}

// A module's model holds only its own types.
function pruneComponents(document: Json): Json {
  if (!isObject(document.components)) {
    return document;
  }
  const components = document.components;
  const used = new Set<string>();
  const use = (ref: string): void => {
    // A reference into a component (`Foo/properties/x`) uses the component itself.
    const key = componentKey(ref)?.split('\u0000').slice(0, 2).join('\u0000');
    if (key === undefined || used.has(key)) {
      return;
    }
    used.add(key);
    const [kind, name] = key.split('\u0000');
    const group = kind === undefined ? undefined : components[kind];
    if (name !== undefined && isObject(group)) {
      visit(group[name]);
    }
  };
  const visit = (node: unknown): void => {
    if (Array.isArray(node)) {
      node.forEach(visit);
    } else if (isObject(node)) {
      for (const [key, value] of Object.entries(node)) {
        if (key === '$ref' && typeof value === 'string') {
          use(value);
        }
        // A discriminator maps values to schemas by `$ref` or by bare schema name.
        else if (key === 'mapping' && isObject(value)) {
          for (const target of Object.values(value)) {
            if (typeof target === 'string') {
              use(target.startsWith('#') ? target : `#/components/schemas/${target}`);
            }
          }
        }
        visit(value);
      }
    }
  };
  visit(document.paths);
  visit(document.webhooks);
  const pruned: Json = {};
  for (const [kind, entries] of Object.entries(components)) {
    if (kind === 'securitySchemes' || !isObject(entries)) {
      pruned[kind] = entries;
    } else {
      pruned[kind] = Object.fromEntries(
        Object.entries(entries).filter(([name]) => used.has(`${kind}\u0000${name}`)),
      );
    }
  }
  return { ...document, components: pruned };
}
