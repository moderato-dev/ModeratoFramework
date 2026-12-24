import type { BaseProps } from '@moderato-dev/ui-contracts';

/**
 * A diagram described in Mermaid text: a flow, a sequence, states. A diagram inside a longer text: a `mermaid` code block in `Markdown`.
 * @keyboard None: not interactive.
 * @a11y An image with `label` as its name; what the diagram says must also be in the text around it.
 * @behaviour Safe for text of anyone: no scripts, no HTML and no links, and the text cannot switch them on.
 * @behaviour Drawn after the first draw; until then, and when the text is no valid diagram, the text itself is shown.
 * @behaviour Fits the width it gets, and follows the light and dark colour scheme.
 */
export interface MermaidProps extends BaseProps {
  /** The Mermaid source. */
  diagram: string;
  /** Translated name: what the diagram shows. */
  label: string;
}
