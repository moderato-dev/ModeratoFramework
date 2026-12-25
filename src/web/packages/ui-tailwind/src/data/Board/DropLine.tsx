import { DropIndicator, type DropTarget } from 'react-aria-components';
import styles from '../data.module.css';

/** Where the card lands between two others. */
export const dropLine = (target: DropTarget) =>
  target.type === 'root' ? (
    <></>
  ) : (
    <DropIndicator target={target} className={styles['board__drop'] ?? ''} />
  );
