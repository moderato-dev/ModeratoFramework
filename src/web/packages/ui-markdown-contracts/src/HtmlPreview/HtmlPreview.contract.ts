import type { BaseProps } from '@moderato-dev/ui-contracts';

/**
 * Shows a whole HTML document as its reader gets it, as a mail before it is sent. Text of the app itself: `Markdown`.
 * @keyboard Tab goes into the frame to scroll it, and on to the next control.
 * @a11y A frame named by `title`; its content is read as a document of its own.
 * @behaviour Safe for HTML of anyone: scripts, forms and links in it do not work, and its styles stay inside.
 * @behaviour Images from other addresses may stay away: the content rules of the app count in the preview too.
 */
export interface HtmlPreviewProps extends BaseProps {
  /** Name of the frame for a screen reader: "Preview of the mail". */
  title: string;
  /** The whole HTML document. */
  html: string;
}
