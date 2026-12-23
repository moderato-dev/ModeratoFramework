export interface Parameter {
  name: string;
  type: string;
  optional: boolean;
}

export interface Operation {
  name: string;
  method: string;
  parameters: Parameter[];
  /** Names of the parameters the URL is built from (path parameters, the query string object). */
  inUrl: string[];
}

/** Splits `a: A, b?: Map<K, V>,` at the top-level commas. */
function parametersOf(list: string): Parameter[] {
  const parts: string[] = [];
  let depth = 0;
  let current = '';
  for (const char of list) {
    if ('<{(['.includes(char)) {
      depth++;
    } else if ('>})]'.includes(char)) {
      depth--;
    }
    if (char === ',' && depth === 0) {
      parts.push(current);
      current = '';
    } else {
      current += char;
    }
  }
  parts.push(current);
  return parts
    .map((part) => part.trim())
    .filter(Boolean)
    .map((part) => {
      const match = /^(\w+)(\??):\s*([\s\S]+)$/.exec(part);
      if (match === null) {
        throw new Error(
          `moderato-api: cannot read the parameter '${part}': the orval output format changed.`,
        );
      }
      return {
        name: match[1] ?? '',
        optional: match[2] === '?',
        type: (match[3] ?? '').replace(/\s+/g, ' '),
      };
    })
    .filter((parameter) => parameter.name !== 'options');
}

/** The operations of an orval module file: name, HTTP method, parameters in call order. */
export function operationsOf(source: string): Operation[] {
  const urlParameters = new Map<string, string[]>();
  for (const match of source.matchAll(/^export const (get\w+Url) = \(([^)]*)\)/gm)) {
    urlParameters.set(
      match[1] ?? '',
      parametersOf(match[2] ?? '').map((p) => p.name),
    );
  }
  const operations: Operation[] = [];
  for (const chunk of source.split(/^(?=export const )/m)) {
    const signature = /^export const (\w+) = async \(([\s\S]*?)\): Promise</.exec(chunk);
    if (signature === null) {
      continue;
    }
    const name = signature[1] ?? '';
    const method = /method: '(\w+)'|jsonRequestOptions\('(\w+)'/.exec(chunk);
    if (method === null) {
      throw new Error(
        `moderato-api: no HTTP method found for ${name}: the orval output format changed.`,
      );
    }
    operations.push({
      name,
      method: method[1] ?? method[2] ?? '',
      parameters: parametersOf(signature[2] ?? ''),
      inUrl: urlParameters.get(`get${name.charAt(0).toUpperCase()}${name.slice(1)}Url`) ?? [],
    });
  }
  return operations;
}
