# FileList

<!-- Generated from src/web/packages/ui-contracts/src/data/FileList/FileList.contract.ts: node scripts/component-docs.mjs -->

Files that are saved, with name, size, small image and download. To add files: `FileField`; nothing yet: `EmptyState`.

```tsx
import { FileList } from '@moderato-dev/ui-contracts/components';

<FileList label="Attachments" files={files} />

<FileList label="Attachments to edit" files={files.slice(0, 2)} onRemove={() => undefined} />
```

## Behaviour

- Keyboard: Tab reaches the name of each file, which downloads it, and its remove button.
- Accessibility: A list with a name; each file is a link with its name, the small image is decoration.
- Downloads through a normal link: the user stays on the page, and the server checks the access on every click.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`label` (required)|`string`||What these files are, for screen readers: "Attachments".|
|`files` (required)|`readonly FileListItem[]`||The files, in the order to show them.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|

## Events

|Name|Type|Default|What|
|-|-|-|-|
|`onRemove`|`(id: string) => void`||Shows a remove button on each file; the caller asks for confirmation and deletes it.|

## Types

```ts
/** One saved file. */
export interface FileListItem {
  /** ID of the file; comes back in `onRemove`. */
  id: string;
  /** File name with its extension. */
  name: string;
  /** Size in bytes. */
  size: number;
  /** Where the browser downloads it: the endpoint of the module that owns the file. */
  downloadUrl: string;
  /** Address of a small image of the file; without one its type is shown (`PDF`). */
  previewUrl?: string;
}
```
