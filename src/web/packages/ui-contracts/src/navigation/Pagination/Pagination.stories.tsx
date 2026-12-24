import { Pagination } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';
import { useState } from 'react';

const meta = { title: 'Navigation/Pagination' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

function PaginationDemo({
  initialPage,
  totalItems,
  withPageSize,
}: {
  initialPage: number;
  totalItems: number;
  withPageSize?: boolean;
}) {
  const [page, setPage] = useState(initialPage);
  const [pageSize, setPageSize] = useState(25);
  const totalPages = Math.max(1, Math.ceil(totalItems / pageSize));
  return (
    <Pagination
      page={page}
      pageSize={pageSize}
      totalItems={totalItems}
      totalPages={totalPages}
      onPageChange={setPage}
      {...(withPageSize
        ? {
            onPageSizeChange: (size: number) => {
              setPageSize(size);
              setPage(1);
            },
          }
        : {})}
    />
  );
}

export const FirstPage: Story = {
  render: () => <PaginationDemo initialPage={1} totalItems={480} withPageSize />,
};
export const MiddlePage: Story = {
  render: () => <PaginationDemo initialPage={8} totalItems={480} />,
};
export const SinglePage: Story = {
  render: () => <PaginationDemo initialPage={1} totalItems={7} />,
};
export const NoResults: Story = { render: () => <PaginationDemo initialPage={1} totalItems={0} /> };
