/** The HTTP status codes the framework and apps compare against. */
export const httpStatus = {
  noContent: 204,
  resetContent: 205,
  notModified: 304,
  badRequest: 400,
  unauthorized: 401,
  forbidden: 403,
  notFound: 404,
  requestTimeout: 408,
  conflict: 409,
  tooManyRequests: 429,
  serverError: 500,
} as const;
