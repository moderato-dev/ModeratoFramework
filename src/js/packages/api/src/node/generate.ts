import openapiTS, { astToString } from 'openapi-typescript';
import ts from 'typescript';

export interface GenerateSchemaOptions {
  /** Shown in the header (path of the committed OpenAPI file). */
  source: string;
}

type Json = Record<string, unknown>;

/** Synthetic path prefix: the QUERY operation travels as a `post` of this path through openapi-typescript. */
const marker = '\u0000QUERY ';

const isObject = (value: unknown): value is Json =>
  typeof value === 'object' && value !== null && !Array.isArray(value);

/**
 * openapi-typescript 7 ignores OpenAPI 3.2 `query` operations (and 3.1 `x-oai-additionalOperations.QUERY`).
 * Move each to a synthetic path as `post` so it is typed, then put it back as `query` on the real path in the AST.
 */
function liftQueryOperations(document: Json): { document: Json; queryPaths: string[] } {
  if (!isObject(document.paths)) return { document, queryPaths: [] };
  const paths: Json = {};
  const queryPaths: string[] = [];
  for (const [path, item] of Object.entries(document.paths)) {
    if (!isObject(item)) {
      paths[path] = item;
      continue;
    }
    const { query, ['x-oai-additionalOperations']: additional, ...rest } = item;
    const fromExtension = isObject(additional) ? additional.QUERY : undefined;
    const operation = query ?? fromExtension;
    const others = isObject(additional)
      ? Object.fromEntries(Object.entries(additional).filter(([m]) => m !== 'QUERY'))
      : {};
    paths[path] = Object.keys(others).length ? { ...rest, 'x-oai-additionalOperations': others } : rest;
    if (isObject(operation)) {
      paths[`${marker}${path}`] = {
        ...(isObject(rest.parameters) || Array.isArray(rest.parameters) ? { parameters: rest.parameters } : {}),
        post: operation,
      };
      queryPaths.push(path);
    }
  }
  return { document: { ...document, paths }, queryPaths };
}

const nameOf = (member: ts.TypeElement): string | undefined =>
  member.name && (ts.isStringLiteral(member.name) || ts.isIdentifier(member.name)) ? member.name.text : undefined;

function withQueryMembers(nodes: readonly ts.Node[], queryPaths: readonly string[]): ts.Node[] {
  if (!queryPaths.length) return [...nodes];
  const f = ts.factory;
  return nodes.map((node) => {
    if (!ts.isInterfaceDeclaration(node) || node.name.text !== 'paths') return node;
    const members = [...node.members];
    const realByPath = new Map(members.map((m) => [nameOf(m), m]));
    const result: ts.TypeElement[] = [];
    const queryTypes = new Map<string, ts.TypeNode>();
    for (const member of members) {
      const name = nameOf(member);
      if (
        name?.startsWith(marker) &&
        ts.isPropertySignature(member) &&
        member.type &&
        ts.isTypeLiteralNode(member.type)
      ) {
        const post = member.type.members.find((m) => nameOf(m) === 'post');
        if (post && ts.isPropertySignature(post) && post.type) queryTypes.set(name.slice(marker.length), post.type);
      }
    }
    const queryMember = (type: ts.TypeNode): ts.PropertySignature =>
      f.createPropertySignature(undefined, f.createIdentifier('query'), undefined, type);
    for (const member of members) {
      const name = nameOf(member);
      if (name?.startsWith(marker)) {
        const path = name.slice(marker.length);
        if (
          realByPath.has(path) ||
          !ts.isPropertySignature(member) ||
          !member.type ||
          !ts.isTypeLiteralNode(member.type)
        )
          continue;
        // Path with only a QUERY operation: rename the synthetic member, `post` becomes `query`.
        const type = member.type.members.map((m) =>
          nameOf(m) === 'post' && ts.isPropertySignature(m) && m.type ? queryMember(m.type) : m,
        );
        result.push(
          f.createPropertySignature(undefined, f.createStringLiteral(path), undefined, f.createTypeLiteralNode(type)),
        );
        continue;
      }
      const queryType = name ? queryTypes.get(name) : undefined;
      if (queryType && ts.isPropertySignature(member) && member.type && ts.isTypeLiteralNode(member.type)) {
        const type = [...member.type.members, queryMember(queryType)];
        result.push(
          f.updatePropertySignature(
            member,
            member.modifiers,
            member.name,
            member.questionToken,
            f.createTypeLiteralNode(type),
          ),
        );
        continue;
      }
      result.push(member);
    }
    return f.updateInterfaceDeclaration(
      node,
      node.modifiers,
      node.name,
      node.typeParameters,
      node.heritageClauses,
      result,
    );
  });
}

/** TypeScript types (`paths`, `components`, `operations`) for openapi-fetch, including QUERY operations. */
export async function generateSchema(document: Json, options: GenerateSchemaOptions): Promise<string> {
  const lifted = liftQueryOperations(document);
  const ast = await openapiTS(lifted.document as unknown as Parameters<typeof openapiTS>[0], {
    silent: true,
    defaultNonNullable: false,
  });
  const body = astToString(withQueryMembers(ast, lifted.queryPaths)).replace(/\r\n/g, '\n');
  return `// Generated by moderato-api from ${options.source}. Do not edit: run \`moderato-api generate\`.\n${body}`;
}
