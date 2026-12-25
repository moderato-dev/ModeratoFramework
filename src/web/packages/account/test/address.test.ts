import { expect, it } from 'vitest';
import { pageOf } from '../src/address.js';

it.each([
  ['/account', 'signIn', ''],
  ['/account/', 'signIn', ''],
  ['/t/acme/account', 'signIn', '/t/acme'],
  ['/sign-in-refused', 'refused', ''],
  ['/t/acme/sign-in-refused', 'refused', '/t/acme'],
  ['/account/connect-refused', 'connectRefused', ''],
  ['/t/acme/account/connect-refused', 'connectRefused', '/t/acme'],
])('%s is the page %s of the tenant path "%s"', (pathname, page, base) => {
  expect(pageOf(pathname)).toEqual({ page, base });
});
