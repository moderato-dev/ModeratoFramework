const right = /\.audit\.read-(changes|views|security)$/;

/** A right on the records of at least one module (`orders.audit.read-changes`), for the whole tenant. */
export const canReadAudit = (granted: ReadonlySet<string>): boolean =>
  [...granted].some((permission) => right.test(permission));
