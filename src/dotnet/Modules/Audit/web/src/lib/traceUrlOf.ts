/** The page of a trace in the app's monitoring tool: `auditTraceUrl` of `config.json`, with `{traceId}` in it. */
export function traceUrlOf(template: unknown, traceId: string | null | undefined) {
  return typeof template === 'string' && /^https?:\/\//.test(template) && traceId
    ? template.replaceAll('{traceId}', encodeURIComponent(traceId))
    : undefined;
}
