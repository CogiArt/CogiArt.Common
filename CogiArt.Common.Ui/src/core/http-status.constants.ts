// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The HTTP status codes the library reads. RECOVERY_RESTRICTED is no HTTP status: statusOf gives it for a 403 with the restricted mark
 * (a session opened with a recovery code), so every caller's mapping shows the restricted text.
 */
export const HttpStatus = {
  RECOVERY_RESTRICTED: -1,
  UNREACHABLE: 0,
  OK: 200,
  CREATED: 201,
  NO_CONTENT: 204,
  BAD_REQUEST: 400,
  UNAUTHORIZED: 401,
  FORBIDDEN: 403,
  NOT_FOUND: 404,
  CONFLICT: 409,
  PAYLOAD_TOO_LARGE: 413,
  UNSUPPORTED_MEDIA_TYPE: 415,
  TOO_MANY_REQUESTS: 429,
  INTERNAL_SERVER_ERROR: 500,
  BAD_GATEWAY: 502,
} as const;
