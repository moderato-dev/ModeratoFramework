const allowed = /^(?:https?|mailto|tel)$/i;

/** The address when following it cannot run a script, else nothing. */
export function safeUrl(url: string): string {
  const [beforeColon = '', ...rest] = url.split(':');
  const hasProtocol = rest.length > 0 && !/[/?#]/.test(beforeColon);
  return !hasProtocol || allowed.test(beforeColon) ? url : '';
}

/** `/orders/42`; not `//other.site`, which leaves the app. A backslash arrives encoded. */
export const isAppPath = (url: string) => /^\/(?!\/)/.test(url);
