import { commandsCtx, type CmdKey } from '@milkdown/kit/core';
import type { Ctx } from '@milkdown/kit/ctx';
import {
  createCodeBlockCommand,
  removeLinkCommand,
  toggleEmphasisCommand,
  toggleInlineCodeCommand,
  toggleLinkCommand,
  toggleStrongCommand,
  wrapInBlockquoteCommand,
  wrapInBulletListCommand,
  wrapInHeadingCommand,
  wrapInOrderedListCommand,
} from '@milkdown/kit/preset/commonmark';
import {
  insertTableCommand,
  toggleStrikethroughCommand,
  toggleTaskListCommand,
} from '@milkdown/kit/preset/gfm';
import type { UiMessages } from '@moderato-dev/ui-contracts';
import { safeUrl } from '../Markdown/safe-url.js';

export type ToolbarKey = Exclude<
  keyof UiMessages['markdownEditor'],
  'toolbar' | 'linkAddress' | 'loading'
>;

/** What each toolbar button shows (short, hidden from assistive technology) and does. */
export const toolbar: readonly {
  key: ToolbarKey;
  glyph: string;
  run: (ctx: Ctx, ask: () => string | null) => void;
}[] = [
  {
    key: 'bold',
    glyph: 'B',
    run: (c) => {
      call(c, toggleStrongCommand.key);
    },
  },
  {
    key: 'italic',
    glyph: 'I',
    run: (c) => {
      call(c, toggleEmphasisCommand.key);
    },
  },
  {
    key: 'strikethrough',
    glyph: 'S',
    run: (c) => {
      call(c, toggleStrikethroughCommand.key);
    },
  },
  {
    key: 'code',
    glyph: '</>',
    run: (c) => {
      call(c, toggleInlineCodeCommand.key);
    },
  },
  {
    key: 'heading',
    glyph: 'H',
    run: (c) => {
      call(c, wrapInHeadingCommand.key, 2);
    },
  },
  {
    key: 'bulletList',
    glyph: '•',
    run: (c) => {
      call(c, wrapInBulletListCommand.key);
    },
  },
  {
    key: 'orderedList',
    glyph: '⒈',
    run: (c) => {
      call(c, wrapInOrderedListCommand.key);
    },
  },
  {
    key: 'taskList',
    glyph: '☑',
    run: (c) => {
      call(c, toggleTaskListCommand.key);
    },
  },
  {
    key: 'quote',
    glyph: '”',
    run: (c) => {
      call(c, wrapInBlockquoteCommand.key);
    },
  },
  {
    key: 'codeBlock',
    glyph: '{ }',
    run: (c) => {
      call(c, createCodeBlockCommand.key);
    },
  },
  {
    key: 'table',
    glyph: '▦',
    run: (c) => {
      call(c, insertTableCommand.key, { row: 3, col: 3 });
    },
  },
  { key: 'link', glyph: '↗', run: addLink },
];

function call<T>(ctx: Ctx, key: CmdKey<T>, payload?: T) {
  ctx.get(commandsCtx).call(key, payload);
}

/** An empty answer removes the link; an address that could run a script is refused. */
function addLink(ctx: Ctx, ask: () => string | null) {
  const address = ask()?.trim();
  if (address === undefined) {
    return;
  }
  if (address === '') {
    call(ctx, removeLinkCommand.key);
  } else if (safeUrl(address) !== '') {
    call(ctx, toggleLinkCommand.key, { href: address });
  }
}
