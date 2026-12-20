import type { FeatureNames } from '../names.js';
import { json } from './package-files.js';

export const int = (format: string) => ({ type: 'integer', format });

/** `CustomerNotes` → `customer-notes`: the module's URL segment. */
export const kebabOf = (pascal: string) => pascal.replace(/(?<=[a-z0-9])(?=[A-Z])/g, '-').toLowerCase();

/** What `dotnet new moderato-feature --kind query` emits: the list operation only, as the host serves it. */
export function openApi(n: FeatureNames, module: string) {
  const item = `${n.pascal}Item`;
  const ref = (name: string) => ({ $ref: `#/components/schemas/${name}` });
  return json({
    openapi: '3.2.0',
    info: {
      title: `${n.title} API`,
      version: '1.0.0',
      description: "Stand-in for the module's operations in the host document.",
    },
    paths: {
      [`/api/${kebabOf(module)}/${n.kebab}`]: {
        get: {
          operationId: `List${n.pascal}`,
          tags: [module],
          parameters: [
            { name: 'Page', in: 'query', schema: { ...int('int32'), default: 1 } },
            { name: 'PageSize', in: 'query', schema: { ...int('int32'), default: 25 } },
          ],
          responses: {
            '200': {
              description: 'OK',
              content: { 'application/json': { schema: ref(`PagedResultOf${item}`) } },
            },
            '400': {
              description: 'Bad Request',
              content: { 'application/problem+json': { schema: ref('HttpValidationProblemDetails') } },
            },
          },
        },
      },
    },
    components: {
      schemas: {
        [item]: {
          type: 'object',
          required: ['id', 'name'],
          properties: { id: { type: 'string', format: 'uuid' }, name: { type: 'string' } },
        },
        [`PagedResultOf${item}`]: {
          type: 'object',
          required: ['items', 'page', 'pageSize', 'totalItems'],
          properties: {
            items: { type: 'array', items: ref(item) },
            page: int('int32'),
            pageSize: int('int32'),
            totalItems: int('int64'),
            totalPages: { ...int('int32'), readOnly: true },
          },
        },
        HttpValidationProblemDetails: {
          type: 'object',
          properties: {
            type: { type: ['string', 'null'] },
            title: { type: ['string', 'null'] },
            status: { type: ['integer', 'null'], format: 'int32' },
            detail: { type: ['string', 'null'] },
            errors: { type: 'object', additionalProperties: { type: 'array', items: { type: 'string' } } },
          },
        },
      },
    },
  });
}
