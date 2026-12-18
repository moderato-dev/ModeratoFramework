import { defineSearch, listSearch, type SearchOf } from '@moderato-dev/shell';

/** The list page's URL state: `?page=2&q=ada&sort=name`. */
export const demoSearchSchema = listSearch(['name'], { sort: 'name' });
export const validateDemoSearch = defineSearch(demoSearchSchema);
export type DemoSearch = SearchOf<typeof demoSearchSchema>;
