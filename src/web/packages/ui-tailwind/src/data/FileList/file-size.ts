const bytesPerStep = 1024;
const fractionBelow = 10;

const units = ['byte', 'kilobyte', 'megabyte', 'gigabyte'] as const;

/** `1536` → `1.5 kB`, in steps of 1024 as the limits of the server (`10.Megabytes`). */
export function formatFileSize(bytes: number, locale: string): string {
  let size = bytes;
  let step = 0;
  while (size >= bytesPerStep && step < units.length - 1) {
    size /= bytesPerStep;
    step += 1;
  }
  return new Intl.NumberFormat(locale, {
    style: 'unit',
    unit: units[step],
    maximumFractionDigits: size < fractionBelow ? 1 : 0,
  }).format(size);
}
