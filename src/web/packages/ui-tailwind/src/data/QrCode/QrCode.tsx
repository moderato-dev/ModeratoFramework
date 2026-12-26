import type { QrCodeProps } from '@moderato-dev/ui-contracts';
import { encode } from 'uqr';
import styles from './QrCode.module.css';

const quietZone = 4; // in squares: a scanner needs this empty border

export function QrCode({ value, label, testId }: QrCodeProps) {
  const { data, size } = encode(value, { ecc: 'M', border: quietZone });
  const squares = data.flatMap((row, y) =>
    row.flatMap((isDark, x) => (isDark ? [`M${String(x)} ${String(y)}h1v1h-1z`] : [])),
  );
  return (
    <svg
      className={styles['qr-code']}
      viewBox={`0 0 ${String(size)} ${String(size)}`}
      role="img"
      aria-label={label}
      data-testid={testId}
    >
      {/* Not from the theme: a camera reads dark on white. */}
      <rect width={size} height={size} fill="white" />
      <path d={squares.join('')} fill="black" />
    </svg>
  );
}
