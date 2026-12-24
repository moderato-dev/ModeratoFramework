import { DescriptionList, Heading, Stack, Text } from './components.js';
import { ContractDocsTable, withCode, type MemberDoc } from './contract-docs-table.js';
import { componentDocs } from './component-docs.gen.js';
import type { ContractName } from './names.js';

/** The texts of one contract: `component-docs.gen.ts`, made by `scripts/component-docs.mjs`. */
export interface ComponentDoc {
  text: string;
  keyboard: readonly string[];
  a11y: readonly string[];
  behaviour: readonly string[];
  props: readonly MemberDoc[];
  events: readonly MemberDoc[];
  types: readonly string[];
}

const lines = (texts: readonly string[]) => texts.map((text) => <p key={text}>{withCode(text)}</p>);

/** The docs page of one component in Storybook: the texts of its contract. */
export function ContractDocs({ name }: { name: ContractName }) {
  const doc = componentDocs[name];
  return (
    <Stack gap="lg">
      <Heading level={1}>{name}</Heading>
      <Text>{withCode(doc.text)}</Text>
      <DescriptionList
        items={[
          { term: 'Keyboard', description: lines(doc.keyboard) },
          { term: 'Accessibility', description: lines(doc.a11y) },
          { term: 'Behaviour', description: lines(doc.behaviour) },
        ]}
      />
      <Heading level={2}>Props</Heading>
      <ContractDocsTable caption="Props" members={doc.props} />
      {doc.events.length > 0 ? (
        <>
          <Heading level={2}>Events</Heading>
          <ContractDocsTable caption="Events" members={doc.events} />
        </>
      ) : null}
      {doc.types.length > 0 ? (
        <>
          <Heading level={2}>Types</Heading>
          <pre style={{ whiteSpace: 'pre-wrap' }}>{doc.types.join('\n\n')}</pre>
        </>
      ) : null}
    </Stack>
  );
}
