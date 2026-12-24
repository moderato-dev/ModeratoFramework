import { useId, type JSX } from 'react';
import type { ExtraProps } from 'react-markdown';
import styles from './Markdown.module.css';
import { TaskLabelContext } from './task-label.js';

export function MarkdownListItem({
  id,
  className,
  children,
}: JSX.IntrinsicElements['li'] & ExtraProps) {
  const labelId = useId();
  if (!className?.includes('task-list-item')) {
    return <li id={id}>{children}</li>;
  }
  return (
    <TaskLabelContext value={labelId}>
      <li id={labelId} className={styles.markdown__task}>
        {children}
      </li>
    </TaskLabelContext>
  );
}
