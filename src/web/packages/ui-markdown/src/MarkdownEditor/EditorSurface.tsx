import { editorViewCtx } from '@milkdown/kit/core';
import { useUiEnvironment } from '@moderato-dev/ui-contracts';
import { toolbar } from './commands.js';
import styles from './MarkdownEditor.module.css';
import { useMilkdown, type EditorState } from './useMilkdown.js';

export interface EditorSurfaceProps extends EditorState {
  placeholder: string | undefined;
}

/** The editor and its toolbar; with `commands.ts` and `useMilkdown.ts` the only files that know the library. */
export default function EditorSurface({ placeholder, ...state }: EditorSurfaceProps) {
  const text = useUiEnvironment().messages.markdownEditor;
  const { host, editor } = useMilkdown(state);
  return (
    <>
      {state.isEditable ? (
        <div role="group" aria-label={text.toolbar} className={styles.toolbar}>
          {toolbar.map(({ key, glyph, run }) => (
            <button
              key={key}
              type="button"
              className={styles.tool}
              aria-label={text[key]}
              title={text[key]}
              onMouseDown={(event) => {
                event.preventDefault();
              }}
              onClick={() => {
                editor.current?.action((ctx) => {
                  run(ctx, () => window.prompt(text.linkAddress));
                  ctx.get(editorViewCtx).focus();
                });
              }}
            >
              <span aria-hidden="true">{glyph}</span>
            </button>
          ))}
        </div>
      ) : null}
      <div className={styles.editing}>
        <div ref={host} className={styles.host} />
        {placeholder && state.value.trim() === '' ? (
          <span className={styles.placeholder} aria-hidden="true">
            {placeholder}
          </span>
        ) : null}
      </div>
    </>
  );
}
