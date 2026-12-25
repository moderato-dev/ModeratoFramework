import type { TemplateFieldOption } from '@moderato-dev/ui-markdown-contracts';
import { useLayoutEffect, useRef, useState, type KeyboardEvent } from 'react';
import {
  completionAt,
  insertBlock,
  insertField,
  matching,
  replace,
  type Edit,
} from './completion.js';

type TextControl = HTMLInputElement | HTMLTextAreaElement;

interface TemplateText {
  value: string;
  onChange: (value: string) => void;
  fields: readonly TemplateFieldOption[];
}

/** The text, its cursor and the list of fields that opens while a field is typed. */
export function useTemplateText({ value, onChange, fields }: TemplateText) {
  const control = useRef<TextControl>(null);
  const nextCursor = useRef<number>(null);
  const hadFocus = useRef(false);
  const [cursor, setCursor] = useState<number | null>(null);
  const [active, setActive] = useState(0);
  const completion = cursor === null ? null : completionAt(value, cursor);
  const options = completion ? matching(fields, completion.query) : [];
  const isOpen = options.length > 0;

  // React puts the cursor at the end when the value changes from code: set it after the change.
  useLayoutEffect(() => {
    if (nextCursor.current !== null) {
      control.current?.focus();
      control.current?.setSelectionRange(nextCursor.current, nextCursor.current);
      nextCursor.current = null;
    }
  }, [value]);

  const close = () => {
    setCursor(null);
  };
  const apply = (edit: Edit, isTyping = false) => {
    nextCursor.current = edit.cursor;
    setActive(0);
    setCursor(isTyping ? edit.cursor : null);
    onChange(edit.value);
  };
  const choose = (field: TemplateFieldOption | undefined) => {
    if (completion && field) {
      apply(insertField(value, completion, field));
    }
  };
  // Before the first focus the browser says the cursor is at the start: insert at the end then.
  const selection = () => {
    const element = hadFocus.current ? control.current : null;
    return {
      from: element?.selectionStart ?? value.length,
      to: element?.selectionEnd ?? value.length,
    };
  };

  const onKeyDown = (event: KeyboardEvent) => {
    if (!isOpen || event.nativeEvent.isComposing) {
      return;
    }
    const step = { ArrowDown: 1, ArrowUp: -1 }[event.key];
    if (step) {
      setActive((active + step + options.length) % options.length);
    } else if ((event.key === 'Enter' || event.key === 'Tab') && !event.shiftKey) {
      choose(options[active]);
    } else if (event.key === 'Escape') {
      close();
    } else {
      return;
    }
    event.preventDefault();
    event.stopPropagation();
  };

  return {
    control,
    options,
    isOpen,
    active,
    choose,
    close,
    onKeyDown,
    onFocus: () => {
      hadFocus.current = true;
    },
    onType: (element: TextControl) => {
      setActive(0);
      setCursor(element.selectionStart);
      onChange(element.value);
    },
    /** Closes the list when the cursor leaves the field that is typed. */
    onSelect: (element: TextControl) => {
      if (cursor !== null && element.selectionStart !== cursor) {
        close();
      }
    },
    startField: () => {
      const { from, to } = selection();
      apply(replace(value, from, to, '{{ '), true);
    },
    addBlock: (block: string) => {
      const { from, to } = selection();
      apply(insertBlock(value, from, to, block));
    },
  };
}
