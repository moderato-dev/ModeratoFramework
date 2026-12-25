import {
  Editor,
  defaultValueCtx,
  editorViewCtx,
  editorViewOptionsCtx,
  rootCtx,
  serializerCtx,
} from '@milkdown/kit/core';
import { clipboard } from '@milkdown/kit/plugin/clipboard';
import { frontmatter } from '@milkdown/kit/plugin/frontmatter';
import { history } from '@milkdown/kit/plugin/history';
import { listener, listenerCtx } from '@milkdown/kit/plugin/listener';
import { commonmark, listItemKeymap } from '@milkdown/kit/preset/commonmark';
import { gfm, taskCheckboxPlugin } from '@milkdown/kit/preset/gfm';
import { useEffect, useLayoutEffect, useRef } from 'react';
import { flush, syncValue } from './syncValue.js';
import styles from './MarkdownEditor.module.css';

export interface EditorState {
  value: string;
  onChange: (value: string) => void;
  onBlur: (() => void) | undefined;
  id: string | undefined;
  labelId: string;
  describedBy: string | undefined;
  isInvalid: boolean;
  isRequired: boolean | undefined;
  isEditable: boolean;
}

/** Runs the editor in the element of the returned ref; `editor` is set once it is ready. */
export function useMilkdown(state: EditorState) {
  const host = useRef<HTMLDivElement>(null);
  const editor = useRef<Editor | null>(null);
  // The Markdown the editor shows now; a `value` that differs came from outside.
  const shown = useRef(state.value);
  const quiet = useRef(true);
  const latest = useRef(state);
  useLayoutEffect(() => {
    latest.current = state;
  });

  useEffect(() => {
    const root = host.current;
    if (!root) {
      return;
    }
    let disposed = false;
    const made = Editor.make()
      .config((ctx) => {
        ctx.set(rootCtx, root);
        ctx.set(defaultValueCtx, shown.current);
        ctx.update(editorViewOptionsCtx, (options) => ({
          ...options,
          editable: () => latest.current.isEditable,
          attributes: () => attributesOf(latest.current),
        }));
        // Tab leaves the editor, also in a list; Ctrl+] and Ctrl+[ indent.
        ctx.update(listItemKeymap.key, (keys) => ({
          ...keys,
          SinkListItem: { ...keys.SinkListItem, shortcuts: 'Mod-]' },
          LiftListItem: { ...keys.LiftListItem, shortcuts: 'Mod-[' },
        }));
        ctx
          .get(listenerCtx)
          .updated((c, doc) => {
            if (!quiet.current) {
              shown.current = c.get(serializerCtx)(doc);
              latest.current.onChange(shown.current);
            }
          })
          .blur((c) => {
            // The debounced report goes first, so onBlur sees the whole text.
            c.get(listenerCtx).flusher?.();
            latest.current.onBlur?.();
          });
      })
      .use(commonmark)
      .use(gfm)
      .use(taskCheckboxPlugin)
      .use(frontmatter)
      .use(history)
      .use(clipboard)
      .use(listener);
    void made.create().then(() => {
      if (disposed) {
        void made.destroy();
        return;
      }
      editor.current = made;
      quiet.current = false;
      syncValue(made, latest.current.value, shown, quiet);
      made.ctx.get(editorViewCtx).setProps({});
    });
    return () => {
      disposed = true;
      if (editor.current === made) {
        editor.current = null;
        // Report the debounced text first; the quiet flag only silences the destroy.
        flush(made);
        quiet.current = true;
        void made.destroy();
      }
      quiet.current = true;
    };
  }, []);

  useEffect(() => {
    if (editor.current) {
      syncValue(editor.current, state.value, shown, quiet);
    }
  }, [state.value]);

  // Attributes and editable are read from `latest`: ask the view to read them again.
  const { describedBy, isInvalid, isRequired, isEditable, labelId, id } = state;
  useEffect(() => {
    editor.current?.ctx.get(editorViewCtx).setProps({});
  }, [describedBy, isInvalid, isRequired, isEditable, labelId, id]);

  return { host, editor };
}

function attributesOf(now: EditorState): Record<string, string> {
  const attributes: Record<string, string> = {
    class: styles.surface ?? '',
    role: 'textbox',
    'aria-multiline': 'true',
    'aria-labelledby': now.labelId,
  };
  if (now.id) {
    attributes.id = now.id;
    attributes.tabindex = '0';
  }
  if (now.describedBy) {
    attributes['aria-describedby'] = now.describedBy;
  }
  if (now.isInvalid) {
    attributes['aria-invalid'] = 'true';
  }
  if (now.isRequired) {
    attributes['aria-required'] = 'true';
  }
  if (!now.isEditable) {
    attributes['aria-readonly'] = 'true';
  }
  return attributes;
}
