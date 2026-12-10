# State and data

|State|Where|
|-|-|
|Server data|TanStack Query|
|Filters, sort, paging, tab|URL (typed Router search params)|
|Other|Local component state|
|Global store|Only if truly needed|

```ts
export const customerQueries = {
  all: () => ['customers'] as const,
  list: (filters: CustomerFilters) =>
    queryOptions({
      queryKey: [...customerQueries.all(), 'list', filters] as const,
      queryFn: ({ signal }) => api.customers.list(filters, { signal }),
      staleTime: 30_000,
    }),
};
export const useCustomersList = (filters: CustomerFilters) => useQuery(customerQueries.list(filters));
```

- Mutations invalidate related keys. Tables use offset paging, page in the URL.
- Performance: lazy routes per feature, bundle budget failing CI, Core Web Vitals via OTel.
