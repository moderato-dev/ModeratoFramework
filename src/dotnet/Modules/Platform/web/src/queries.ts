import type { ListQuery } from '@moderato-dev/shell';
import {
  searchDeadLettersQuery,
  viewDeadLetterContentQuery,
} from './api/generated/platform/index.js';
import type { DeadLetterKindFilter } from './lib/platformPermissions.js';

export const findDeadLetters = (list: ListQuery & { kind?: DeadLetterKindFilter | undefined }) =>
  searchDeadLettersQuery({
    page: list.page,
    pageSize: list.pageSize,
    ...(list.q ? { search: list.q } : {}),
    ...(list.kind ? { kind: list.kind } : {}),
  });

export const readDeadLetterContent = viewDeadLetterContentQuery;
