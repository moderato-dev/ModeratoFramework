import type { Editor } from '@milkdown/kit/core';
import { listenerCtx } from '@milkdown/kit/plugin/listener';
import { replaceAll } from '@milkdown/kit/utils';

/** Shows a `value` that came from outside, without reporting it as an edit. */
export function syncValue(
  made: Editor,
  value: string,
  shown: { current: string },
  quiet: { current: boolean },
): void {
  if (value === shown.current) {
    return;
  }
  quiet.current = true;
  made.action(replaceAll(value));
  flush(made); // else the debounced report of the new text comes after `quiet`
  shown.current = value;
  quiet.current = false;
}

/** Reports a pending (debounced) edit now. */
export function flush(made: Editor): void {
  made.ctx.get(listenerCtx).flusher?.();
}
