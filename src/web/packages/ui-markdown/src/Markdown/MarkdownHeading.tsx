import { Heading } from '@moderato-dev/ui-contracts/components';
import type { HeadingProps } from '@moderato-dev/ui-contracts';
import type { JSX } from 'react';
import type { ExtraProps } from 'react-markdown';

export function MarkdownHeading({ node, children }: JSX.IntrinsicElements['h1'] & ExtraProps) {
  const level = Number(node?.tagName.slice(1)) as HeadingProps['level'];
  return <Heading level={level}>{children}</Heading>;
}
