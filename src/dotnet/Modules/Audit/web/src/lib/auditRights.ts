const right = /^(.+)\.audit\.read-(changes|views|security)$/;

/** The modules whose records the user may see: a right per module (`orders.audit.read-changes`). */
export const auditedModulesOf = (granted: ReadonlySet<string>): string[] =>
  [...new Set([...granted].flatMap((permission) => right.exec(permission)?.[1] ?? []))].sort();

export const canReadAudit = (granted: ReadonlySet<string>): boolean =>
  auditedModulesOf(granted).length > 0;
