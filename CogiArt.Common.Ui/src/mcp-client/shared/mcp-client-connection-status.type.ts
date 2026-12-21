// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export type McpClientConnectionStatus =
  | 'NeverChecked'
  | 'Ok'
  | 'Unauthorized'
  | 'Unreachable'
  | 'AddressRefused'
  | 'Redirected'
  | 'Timeout'
  | 'TooLarge'
  | 'ProtocolError'
  | 'TooManyTools'
  | 'ServerError'
  | 'TokenUnreadable';
