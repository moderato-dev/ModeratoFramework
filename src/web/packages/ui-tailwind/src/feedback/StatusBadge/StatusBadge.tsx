import type { StatusBadgeProps, StatusKind, Tone } from '@moderato-dev/ui-contracts';
import styles from '../feedback.module.css';
import { Badge } from '../Badge/Badge.js';

/** The one place that decides how a status looks: tone and icon (a path in a 16 × 16 box) per kind. */
const looks: Record<StatusKind, { tone: Tone; icon: string }> = {
  draft: { tone: 'neutral', icon: 'M3 13l1-3 7-7 2 2-7 7z' },
  waiting: { tone: 'info', icon: 'M8 2a6 6 0 1 0 0 12A6 6 0 0 0 8 2M8 5v3l2 2' },
  running: { tone: 'info', icon: 'M13 8a5 5 0 1 1-2-4M11 1v3H8' },
  active: { tone: 'success', icon: 'M8 5a3 3 0 1 0 0 6a3 3 0 0 0 0-6M8 7v2' },
  done: { tone: 'success', icon: 'M3 8l4 4 6-8' },
  attention: { tone: 'warning', icon: 'M8 2l6 12H2zM8 7v3M8 12v.1' },
  failed: { tone: 'danger', icon: 'M4 4l8 8M12 4l-8 8' },
  inactive: { tone: 'neutral', icon: 'M3 8h10' },
};

/** A `Badge` with the tone and icon of the status kind. */
export function StatusBadge({ kind, children, testId }: StatusBadgeProps) {
  const { tone, icon } = looks[kind];
  return (
    <Badge tone={tone} {...(testId === undefined ? {} : { testId })}>
      <svg
        className={styles['badge__icon']}
        viewBox="0 0 16 16"
        aria-hidden="true"
        data-status={kind}
      >
        <path d={icon} />
      </svg>
      {children}
    </Badge>
  );
}
