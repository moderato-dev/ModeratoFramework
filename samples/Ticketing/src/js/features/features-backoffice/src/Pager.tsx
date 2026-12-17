import { Pagination } from '@moderato-dev/ui-contracts';
import { useNavigate } from '@tanstack/react-router';

interface Paged {
  page: number;
  pageSize: number;
  totalItems: number;
  totalPages?: number;
}

/** Offset paging with the page in the URL; renders nothing for a single page. */
export function Pager({ data, to }: { data: Paged | undefined; to: string }) {
  const navigate = useNavigate();
  if (!data?.totalPages || data.totalPages <= 1) return null;
  return (
    <Pagination
      page={data.page}
      pageSize={data.pageSize}
      totalItems={data.totalItems}
      totalPages={data.totalPages}
      onPageChange={(page) => {
        void navigate({ to, search: { page } });
      }}
    />
  );
}
