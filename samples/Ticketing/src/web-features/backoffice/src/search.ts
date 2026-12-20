import { defineSearch, searchParam, type SearchOf } from '@moderato-dev/shell';

/** The lists' URL state: `?page=2`. */
export const pageSearchSchema = { page: searchParam.integer({ default: 1, min: 1 }) };
export const validatePageSearch = defineSearch(pageSearchSchema);
export type PageSearch = SearchOf<typeof pageSearchSchema>;
