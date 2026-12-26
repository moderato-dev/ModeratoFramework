import type { BaseProps } from '../../base.js';

/**
 * A QR code for another device to scan, e.g. to set up an authenticator app. Show the same value as text beside it: not everybody can scan.
 * @keyboard None: not interactive.
 * @a11y An image named by `label`; dark on white in every theme, so that a camera reads it.
 * @behaviour A change of `value` draws a new code; it is not announced.
 */
export interface QrCodeProps extends BaseProps {
  /** The text in the code, most often an address. Nothing leaves the browser. */
  value: string;
  /** Translated name: what scanning it does. */
  label: string;
}
