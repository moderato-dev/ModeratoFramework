import type { SidePanelProps } from '@moderato-dev/ui-contracts';
import { ModalPanel } from './ModalPanel.js';
import { RegionPanel } from './RegionPanel.js';

/** Two variants by behaviour (ADR-0060): what the user can reach decides the accessibility. */
export function SidePanel({ isModal = false, ...panel }: SidePanelProps) {
  return isModal ? <ModalPanel {...panel} /> : <RegionPanel {...panel} />;
}
