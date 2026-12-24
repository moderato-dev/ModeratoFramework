import { CodeBlock } from '../shared/CodeBlock.js';
import styles from './Mermaid.module.css';
import { useDrawing } from './use-drawing.js';

/** The drawing, or its source while it loads and when it cannot be drawn. Without `label` the diagram names itself. */
export function Diagram({ source, label }: { source: string; label?: string }) {
  const drawing = useDrawing(source);
  if (!drawing) {
    return <CodeBlock label={label}>{source}</CodeBlock>;
  }
  return (
    <div className={styles.diagram} role="img" aria-label={label ?? drawing.name}>
      <div aria-hidden="true" dangerouslySetInnerHTML={{ __html: drawing.svg }} />
    </div>
  );
}
