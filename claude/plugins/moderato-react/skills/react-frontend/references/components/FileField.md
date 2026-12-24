# FileField

<!-- Generated from src/web/packages/ui-contracts/src/fields/FileField/FileField.contract.ts: node scripts/component-docs.mjs -->

Choose files from the device or drop them, and see how far each one is. In a form: `FileUploadField` of the shell, which uploads them too. Files that are already saved: `FileList`.

```tsx
import { FileField } from '@moderato-dev/ui-contracts/components';

<FileField
  name="floorplan"
  label="Floor plan"
  description="Visitors see it on the event page."
  files={[]}
  onSelect={() => undefined}
  onRemove={() => undefined}
  types={['pdf', 'png']}
  maxSize={10 * megabyte}
/>

<FileField
  name="attachments"
  label="Attachments"
  files={files}
  onSelect={() => undefined}
  onRemove={() => undefined}
  onRetry={() => undefined}
  types={['pdf', 'png']}
  maxSize={10 * megabyte}
  allowsMultiple
/>
```

## Behaviour

- Keyboard: Tab reaches the field and the buttons of each file; Enter or Space on the field opens the file picker of the device.
- Accessibility: A native file input with a visible label; the limits, the description and the error belong to it. A change of state is announced, the percentage is not.
- Holds no files itself: it reports what is chosen or dropped, and shows `files`.
- Reports every file, also one that `types` or `maxSize` do not allow: dropping skips the filter of the picker, so the caller checks.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`files` (required)|`readonly FileFieldItem[]`||The chosen files, in the order to show them.|
|`types`|`readonly string[]`||Extensions without a dot (`['pdf', 'png']`): shown as a hint and offered by the picker.|
|`maxSize`|`number`||Largest file in bytes, shown as a hint.|
|`allowsMultiple`|`boolean`|`false`|Whether more than one file can be chosen.|
|`name` (required)|`string`||Name in the form; also used for the `id` and the link from the `ErrorSummary`.|
|`label` (required)|`string`||Text above or next to the field, always visible.|
|`description`|`string`||Help that stays visible below the field.|
|`error`|`string \| undefined`||Translated error below the field; sets `aria-invalid`.|
|`isRequired`|`boolean`|`false`|Marks the field as required; the form schema does the check.|
|`isDisabled`|`boolean`|`false`|Cannot be used now.|
|`isReadOnly`|`boolean`|`false`|Shows a value that can be read and copied, not changed.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|

## Events

|Name|Type|Default|What|
|-|-|-|-|
|`onSelect` (required)|`(files: File[]) => void`||The user chose or dropped files; one at most without `allowsMultiple`.|
|`onRemove` (required)|`(id: string) => void`||The user takes a file away, or stops its upload.|
|`onRetry`|`(id: string) => void`||The user wants to try a failed file again.|
|`onBlur`|`() => void`||The user left the field: the moment to validate it.|

## Types

```ts
/** How far one chosen file is. */
export type FileFieldState = 'uploading' | 'checking' | 'ready' | 'failed';

/** One chosen file. */
export interface FileFieldItem {
  /** Tells the files apart; comes back in `onRemove` and `onRetry`. */
  id: string;
  /** File name with its extension. */
  name: string;
  /** Size in bytes. */
  size: number;
  /** How far it is: sending, waiting for the virus check, usable, or refused. */
  state: FileFieldState;
  /** How much is sent, from 0 to 100; only while `uploading`. */
  progress?: number;
  /** Translated reason of a `failed` file. */
  error?: string;
  /** Whether trying again can help; shows the button for `onRetry`. @defaultValue `false` */
  canRetry?: boolean;
  /** Address of a small image of the file; without one its type is shown (`PDF`). */
  previewUrl?: string;
}
```
