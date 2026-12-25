import { useUiEnvironment, type PaginationProps } from '@moderato-dev/ui-contracts';
import { useId } from 'react';
import { Button } from '../../actions/Button/Button.js';
import actionStyles from '../../actions/actions.module.css';
import styles from '../navigation.module.css';

const pageSizeSmall = 10;
const pageSizeMedium = 25;
const pageSizeLarge = 50;
const pageSizeLargest = 100;
const defaultPageSizes = [pageSizeSmall, pageSizeMedium, pageSizeLarge, pageSizeLargest];

const pageButtonClass = [
  actionStyles.button,
  actionStyles['button--ghost'],
  actionStyles['button--sm'],
].join(' ');

/** Pages to show: first, last, current ±1, with gaps. */
export function visiblePages(page: number, totalPages: number): (number | 'gap')[] {
  const pages = new Set(
    [1, totalPages, page - 1, page, page + 1].filter((p) => p >= 1 && p <= totalPages),
  );
  const sorted = [...pages].sort((a, b) => a - b);
  return sorted.flatMap((p, i) =>
    i > 0 && p - (sorted[i - 1] ?? p) > 1 ? ['gap' as const, p] : [p],
  );
}

/** Native `<nav>` with buttons; the current page has `aria-current="page"`. */
export function Pagination({
  page,
  pageSize,
  totalItems,
  totalPages,
  onPageChange,
  onPageSizeChange,
  pageSizeOptions = defaultPageSizes,
  testId,
}: PaginationProps) {
  const { messages } = useUiEnvironment();
  const sizeId = useId();
  const idOf = (control: string) => (testId === undefined ? undefined : `${testId}-${control}`);
  const from = totalItems === 0 ? 0 : (page - 1) * pageSize + 1;
  const to = Math.min(page * pageSize, totalItems);
  return (
    <nav className={styles.pagination} aria-label={messages.pagination.label} data-testid={testId}>
      <p className={styles['pagination__range']} aria-live="polite">
        {messages.pagination.range(from, to, totalItems)}
      </p>
      <div className={styles['pagination__pages']}>
        <Button
          size="sm"
          variant="ghost"
          isDisabled={page <= 1}
          onPress={() => {
            onPageChange(page - 1);
          }}
          aria-label={messages.pagination.previous}
          testId={idOf('previous')}
        >
          <span aria-hidden="true">‹</span>
        </Button>
        {visiblePages(page, totalPages).map((p, i) =>
          p === 'gap' ? (
            <span key={`gap-${String(i)}`} className={styles['pagination__gap']} aria-hidden="true">
              …
            </span>
          ) : (
            <button
              key={p}
              type="button"
              className={`${styles['pagination__page'] ?? ''} ${pageButtonClass}`}
              aria-current={p === page ? 'page' : undefined}
              aria-label={messages.pagination.page(p)}
              data-testid={idOf(`page-${String(p)}`)}
              onClick={() => {
                if (p !== page) {
                  onPageChange(p);
                }
              }}
            >
              {p}
            </button>
          ),
        )}
        <Button
          size="sm"
          variant="ghost"
          isDisabled={page >= totalPages}
          onPress={() => {
            onPageChange(page + 1);
          }}
          aria-label={messages.pagination.next}
          testId={idOf('next')}
        >
          <span aria-hidden="true">›</span>
        </Button>
      </div>
      {onPageSizeChange ? (
        <div className={styles['pagination__size']}>
          <label htmlFor={sizeId}>{messages.pagination.pageSize}</label>
          <select
            id={sizeId}
            data-testid={idOf('page-size')}
            className={styles['pagination__select']}
            value={pageSize}
            onChange={(e) => {
              onPageSizeChange(Number(e.target.value));
            }}
          >
            {pageSizeOptions.map((size) => (
              <option key={size} value={size}>
                {size}
              </option>
            ))}
          </select>
        </div>
      ) : null}
    </nav>
  );
}
