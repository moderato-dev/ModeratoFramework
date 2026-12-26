import { Text } from '@moderato-dev/ui-contracts/components';
import { Fragment, type ReactNode } from 'react';

const escaped = /\\([\\`*_[\]()<>#|~&])/g;
const inline =
  /\\([\\`*_[\]()<>#|~&])|\*\*((?:\\.|[^\\])+?)\*\*|\[((?:\\[\s\S]|[^\]\\])+)\]\(((?:\\[\s\S]|[^)\s\\])+)\)/g;
const safeLink = /^(https?:|mailto:|tel:|\/(?!\/)|#)/i;

const item = /^\s*[-*] /;

// Text lines and runs of item lines of one block, so `Items:` followed by `- a` is a text and a list.
function splitRuns(lines: string[]): { isList: boolean; lines: string[] }[] {
  const runs: { isList: boolean; lines: string[] }[] = [];
  for (const line of lines) {
    const isList = item.test(line);
    const last = runs.at(-1);
    if (last?.isList === isList) {
      last.lines.push(line);
    } else {
      runs.push({ isList, lines: [line] });
    }
  }
  return runs;
}

function inlineNodes(line: string): ReactNode[] {
  const nodes: ReactNode[] = [];
  let last = 0;
  for (const match of line.matchAll(inline)) {
    nodes.push(line.slice(last, match.index));
    const href = (match[4] ?? '').replace(escaped, '$1');
    if (match[1] !== undefined) {
      nodes.push(match[1]);
    } else if (match[2] !== undefined) {
      nodes.push(<strong key={match.index}>{inlineNodes(match[2])}</strong>);
    } else if (safeLink.test(href)) {
      nodes.push(
        <a key={match.index} href={href} rel="noopener noreferrer">
          {inlineNodes(match[3] ?? '')}
        </a>,
      );
    } else {
      nodes.push(...inlineNodes(match[3] ?? ''));
    }
    last = match.index + match[0].length;
  }
  nodes.push(line.slice(last));
  return nodes;
}

/**
 * The body of a notification: the Markdown an admin may write (bold, lists, links) as elements; never raw HTML, and a
 * link only with http, https, mailto, tel or a path of the app.
 */
export function NotificationBody({
  text,
  muted = false,
  testId,
}: {
  text: string;
  muted?: boolean;
  testId?: string;
}) {
  const blocks = text.split(/\n{2,}/).flatMap((block) => splitRuns(block.split('\n')));
  return (
    <div data-testid={testId}>
      {blocks.map(({ isList, lines }, index) =>
        isList ? (
          <ul key={index}>
            {lines.map((line, i) => (
              <li key={i}>{inlineNodes(line.replace(item, ''))}</li>
            ))}
          </ul>
        ) : (
          <Text key={index} tone={muted ? 'muted' : undefined} size={muted ? 'sm' : undefined}>
            {lines.map((line, i) => (
              <Fragment key={i}>
                {i > 0 ? <br /> : null}
                {inlineNodes(line)}
              </Fragment>
            ))}
          </Text>
        ),
      )}
    </div>
  );
}
