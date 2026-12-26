# UI components

<!-- Generated from the contracts: node scripts/component-docs.mjs -->

Choose here, then open the page of that component only: props, events, behaviour, examples. Not in the list: [ui-and-styling.md](ui-and-styling.md), Known gaps. A UI module is installed on its own: same page, UI modules.

- [Button](components/Button.md): Starts an action: save, open a dialog, submit a form. To go to another page: `Link`.
- [Link](components/Link.md): Goes to another page of the app or to another site. To start an action: `Button`.
- [ToggleButton](components/ToggleButton.md): A choice that stays pressed: a seat, bold text, a filter. An action: `Button`; a setting with its own label: `Switch`; yes or no in a form: `Checkbox`.
- [ToggleButtonGroup](components/ToggleButtonGroup.md): `ToggleButton`s that belong together: a row of seats, text styles, filters. One of a few that is saved with a form: `RadioGroup`.
- [TextField](components/TextField.md): Text on one line, or on more lines with `rows`. A number: `NumberField`; a date: `DateField`.
- [NumberField](components/NumberField.md): A number or an amount, written the way the user's language does (`1.234,5`). Digits that are no quantity (IBAN, postal code): `TextField`.
- [Select](components/Select.md): Choose one of about five to fifteen options from a list that opens. Fewer: `RadioGroup`; a long list to search: `Combobox`.
- [Checkbox](components/Checkbox.md): Yes or no that is saved with the form, or one of several choices. Applies immediately: `Switch`; one of a few: `RadioGroup`. Several choices of one field: one `Checkbox` per choice, all with the `name` of the field; its error on the last one.
- [Switch](components/Switch.md): Turns a setting on or off, immediately and without a save button. Saved with a form: `Checkbox`.
- [RadioGroup](components/RadioGroup.md): Choose one of two to five options that are all visible. More options: `Select`.
- [DateField](components/DateField.md): A calendar date without a time, typed or picked from a calendar. With a time: `DateTimeField`.
- [DateTimeField](components/DateTimeField.md): A moment: a calendar date with a time, typed or picked from a calendar. Only the day: `DateField`.
- [Combobox](components/Combobox.md): Choose one from a long list by typing: a customer, a country. Up to about fifteen choices: `Select`.
- [FileField](components/FileField.md): Choose files from the device or drop them, and see how far each one is. In a form: `FileUploadField` of the shell, which uploads them too. Files that are already saved: `FileList`.
- [Form](components/Form.md): Groups fields with one submit button, with the space between them.
- [Field](components/Field.md): Label, help and error around a control that has no field component of its own. First look for one: `TextField`, `Select`, …
- [ErrorSummary](components/ErrorSummary.md): All errors of a form after a failed submit, above its fields. In a feature: `FormErrorSummary` of the shell, which fills this in.
- [Dialog](components/Dialog.md): Asks for a decision or a few fields before the user goes on. Extra information: `Popover`; a long form: a page.
- [Popover](components/Popover.md): Extra information or a small panel behind a button, without blocking the page. A decision: `Dialog`; actions: `Menu`.
- [Menu](components/Menu.md): A button that opens a list of actions, for example per record. To choose a value: `Select`.
- [Tabs](components/Tabs.md): Parts of one page of which the user sees one at a time. Other pages: `Link`.
- [Breadcrumb](components/Breadcrumb.md): Shows where the user is, highest level first, and jumps to a sibling on any level: an organisation, a project. The app decides the levels.
- [Pagination](components/Pagination.md): Walks through the pages of a list that the server returns in parts, below its `Table`.
- [DescriptionList](components/DescriptionList.md): Facts about one thing as term and value: the read-only details of a record. Many records: `Table`.
- [FileList](components/FileList.md): Files that are saved, with name, size, small image and download. To add files: `FileField`; nothing yet: `EmptyState`.
- [QrCode](components/QrCode.md): A QR code for another device to scan, e.g. to set up an authenticator app. Show the same value as text beside it: not everybody can scan.
- [Spinner](components/Spinner.md): A short wait of unknown length: content that loads. A task with known progress: `Progress`; a running action: `Button` with `isPending`.
- [Progress](components/Progress.md): How far a longer task is: an upload, an export. A short wait of unknown length: `Spinner`.
- [Alert](components/Alert.md): A message inside the page that stays: a failure, a warning, a notice. A short confirmation after an action: a toast (`ToastProvider`).
- [Badge](components/Badge.md): A short category or label next to a name or in a table cell. The status of a record: `StatusBadge`; a message: `Alert`.
- [StatusBadge](components/StatusBadge.md): The status of a record (order, user, document), with the same colour and icon for the same meaning in the whole app. A category or a count: `Badge`.
- [ToastProvider](components/ToastProvider.md): The place where toasts appear, once around the app (the shell renders it). Show one: `useToast().show(…)` from `@moderato-dev/ui-contracts`.
- [AppFrame](components/AppFrame.md): The frame around every page, once per app in its `Layout`: header with navigation, and the page below it. Inside a page: `PageHeader`, `Stack`, `Card`.
- [Stack](components/Stack.md): Puts things below or next to each other with equal space: the default for layout. Equal columns: `Grid`.
- [Grid](components/Grid.md): Equal columns, as many as fit: cards, tiles. One row or column: `Stack`; records: `Table`.
- [Card](components/Card.md): A framed block of content that belongs together, for example in a `Grid`.
- [Heading](components/Heading.md): Heading of a section. The title of the page: `PageHeader`; of a card: `title` of `Card`.
- [Text](components/Text.md): A paragraph. A title: `Heading`; a message that needs attention: `Alert`.
- [EmptyState](components/EmptyState.md): Shown where a list or table would be when there is nothing yet, with the first step.
- [PageHeader](components/PageHeader.md): Top of every page: its title, the way back and the actions for the whole page.
- [SectionLayout](components/SectionLayout.md): A list of sections with the open one beside it, each section a page with its own address: settings. Parts of one page: `Tabs`; details of a record: `SidePanel`.
- [Table](components/Table.md): Many records of one kind in rows and columns, with filters, sorting, selection and a row action. One record: `DescriptionList`.
- [Board](components/Board.md): Cards in columns, and in rows when given, that move by dragging, by keyboard or through a menu: work by state, a story map. Cards that never move: `Table`, or a `Grid` of `Card`s.
- [Tree](components/Tree.md): Things inside things that open and close: folders, a knowledge base, permissions per module. One level: `Table`, or a `Checkbox` per choice.
- [SidePanel](components/SidePanel.md): Details of one thing beside the list or page it comes from. A decision: `Dialog`; details that need the whole page: a page.
- [HtmlPreview](components/HtmlPreview.md): Shows a whole HTML document as its reader gets it, as a mail before it is sent. Text of the app itself: `Markdown`. (UI module: `@moderato-dev/ui-markdown-contracts`)
- [Markdown](components/Markdown.md): Text that a user or an AI wrote in Markdown (an article, a description), shown with headings, lists, tables, code and diagrams. A text of the app itself: `Text`. (UI module: `@moderato-dev/ui-markdown-contracts`)
- [MarkdownEditor](components/MarkdownEditor.md): Field to write a text in Markdown without knowing Markdown: bold, lists, links and tables with a toolbar; the Markdown is what is stored. Show a stored text: `Markdown`; plain text: `TextField`. (UI module: `@moderato-dev/ui-markdown-contracts`)
- [Mermaid](components/Mermaid.md): A diagram described in Mermaid text: a flow, a sequence, states. A diagram inside a longer text: a `mermaid` code block in `Markdown`. (UI module: `@moderato-dev/ui-markdown-contracts`)
- [TemplateField](components/TemplateField.md): Field to write a text with fields of the app in it (`{{ order.number }}`), as a mail: it helps to choose the fields and keeps every character as written. Text without fields: `MarkdownEditor` or `TextField`. (UI module: `@moderato-dev/ui-markdown-contracts`)
