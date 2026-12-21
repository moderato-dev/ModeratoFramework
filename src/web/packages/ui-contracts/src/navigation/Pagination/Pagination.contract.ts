import type { BaseProps } from '../../base.js';

export interface PaginationProps extends BaseProps {
  /** 1-based, as in `PagedResult`. */
  page: number;
  pageSize: number;
  totalItems: number;
  totalPages: number;
  onPageChange: (page: number) => void;
  onPageSizeChange?: (pageSize: number) => void;
  pageSizeOptions?: readonly number[];
}
