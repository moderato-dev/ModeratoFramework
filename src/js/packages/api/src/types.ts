import type { ParamsOption, RequestBodyOption } from 'openapi-fetch';
import type { RequiredKeysOf, SuccessResponseJSON } from 'openapi-typescript-helpers';

/** Headers the client manages: callers never pass them (`ifMatch`/`idempotencyKey` options instead). */
export type ManagedHeader = 'Idempotency-Key' | 'If-Match' | 'If-None-Match' | 'X-CSRF';

type WithoutManagedHeaders<Operation> = Operation extends { parameters: infer P }
  ? Omit<Operation, 'parameters'> & {
      parameters: Omit<P, 'header'> & {
        header?: P extends { header?: infer H }
          ? [H] extends [undefined]
            ? never
            : Omit<NonNullable<H>, ManagedHeader>
          : never;
      };
    }
  : Operation;

/** The generated `paths` with managed headers removed from every operation. */
export type ClientPaths<Paths> = {
  [Path in keyof Paths]: {
    [Method in keyof Paths[Path]]: Method extends 'parameters'
      ? Paths[Path][Method]
      : WithoutManagedHeaders<Paths[Path][Method]>;
  };
};

export type ApiMethod = 'get' | 'post' | 'put' | 'patch' | 'delete' | 'query';

/** Paths that have an operation for `Method` (`query` included). */
export type PathsWith<Paths, Method extends ApiMethod> = {
  [Path in keyof Paths]: Paths[Path] extends { [K in Method]: infer Op }
    ? [Op] extends [never]
      ? never
      : Path
    : never;
}[keyof Paths] &
  string;

export type OperationOf<Paths, Path extends keyof Paths, Method extends ApiMethod> = Paths[Path] extends {
  [K in Method]: infer Op;
}
  ? Op
  : never;

/** Path, query and body parameters of an operation (header parameters other than managed ones included). */
export type OperationInput<Op> = ParamsOption<Op> & RequestBodyOption<Op>;

export interface CallOptions {
  signal?: AbortSignal;
  headers?: Record<string, string>;
  /** `PUT`/`PATCH`/`DELETE`: the data that was read (its captured ETag), its version number, or an ETag. */
  ifMatch?: object | number | string;
  /** `POST`: the key of this create attempt; default a new UUID per call. */
  idempotencyKey?: string;
}

export type CallInit<Op> = OperationInput<Op> & CallOptions;

export type CallArgs<Op> =
  RequiredKeysOf<OperationInput<Op>> extends never ? [init?: CallInit<Op>] : [init: CallInit<Op>];

/** The JSON body of the 2xx response. */
export type ResponseData<Op> = Op extends Record<string | number, unknown> ? SuccessResponseJSON<Op> : never;
