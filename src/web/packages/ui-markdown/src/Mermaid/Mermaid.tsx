import type { MermaidProps } from '@moderato-dev/ui-markdown-contracts';
import { Diagram } from './Diagram.js';

export function Mermaid({ diagram, label, testId }: MermaidProps) {
  return (
    <div data-testid={testId}>
      <Diagram source={diagram} label={label} />
    </div>
  );
}
