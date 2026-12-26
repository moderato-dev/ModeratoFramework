import { Text } from '@moderato-dev/ui-contracts/components';
import { Fragment, type ReactNode } from 'react';

const inline = /\\([\\`*_[\]()<>#|~&])|\*\*(.+?)\*\*|\[([^\]]+)\]\(([^)\s]+)\)/g;
const safeLink = /^(https?:|mailto:|tel:|\/(?!\/)|#)/i;

function inlineNodes(line: string): ReactNode[] {
  const nodes: ReactNode[] = [];
  let last = 0;
  for (const match of line.matchAll(inline)) {
    nodes.push(line.slice(last, match.index));
    if (match[1] !== undefined) {
      nodes.push(match[1]);
    } else if (match[2] !== undefined) {
      nodes.push(<strong key={match.index}>{match[2]}</strong>);
    } else if (safeLink.test(match[4] ?? '')) {
      nodes.push(
        <a key={match.index} href={match[4]} rel="noopener noreferrer">
          {match[3]}
        </a>,
      );
    } else {
      nodes.push(match[3]);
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
  const blocks = text.split(/\n{2,}/).map((block) => block.split('\n'));
  return (
    <div data-testid={testId}>
      {blocks.map((lines, index) =>
        lines.every((line) => /^\s*[-*] /.test(line)) ? (
          <ul key={index}>
            {lines.map((line, i) => (
              <li key={i}>{inlineNodes(line.replace(/^\s*[-*] /, ''))}</li>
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
