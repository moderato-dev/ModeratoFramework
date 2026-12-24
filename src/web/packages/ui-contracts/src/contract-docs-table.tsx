import { Table } from './components.js';

/** One prop or event of a component, as its contract says it. */
export interface MemberDoc {
  name: string;
  isRequired: boolean;
  type: string;
  defaultValue: string;
  text: string;
}

/** Text with its `backticks` shown as code. */
export const withCode = (text: string) =>
  text.split('`').map((part, i) => (i % 2 === 1 ? <code key={i}>{part}</code> : part));

/** The props or events of a component. */
export function ContractDocsTable({
  caption,
  members,
}: {
  caption: string;
  members: readonly MemberDoc[];
}) {
  return (
    <Table
      caption={caption}
      columns={[
        {
          id: 'name',
          header: 'Name',
          cell: (member) => <code>{member.name}</code>,
          isRowHeader: true,
        },
        { id: 'required', header: 'Required', cell: (member) => (member.isRequired ? 'yes' : '') },
        { id: 'type', header: 'Type', cell: (member) => <code>{member.type}</code> },
        { id: 'default', header: 'Default', cell: (member) => withCode(member.defaultValue) },
        { id: 'text', header: 'What', cell: (member) => withCode(member.text) },
      ]}
      rows={members}
      getRowId={(member) => member.name}
    />
  );
}
