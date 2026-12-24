// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { McpClientConnection } from './mcp-client-connection.interface';
import { mcpClientTokenNotice } from './mcp-client-token-notice.helper';

const NOW = Date.parse('2026-12-24T12:00:00Z');
const EXPIRED = '2026-12-24T12:00:00Z';
const IN_14_DAYS = '2027-01-07T12:00:00Z';
const LATER = '2027-01-07T12:00:01Z';
const FAILED = '2026-12-20T03:00:00Z';

const notice = (part: Partial<McpClientConnection>): ReturnType<typeof mcpClientTokenNotice> =>
  mcpClientTokenNotice(
    { enabled: true, madeBySetup: false, tokenExpiresUtc: null, tokenRenewedUtc: null, tokenRenewalFailedUtc: null, ...part } as McpClientConnection,
    NOW,
  );

describe('mcpClientTokenNotice', () => {
  it('says nothing about an unknown end or one more than 14 days away', () => {
    expect(notice({})).toBeNull();
    expect(notice({ tokenExpiresUtc: undefined })).toBeNull();
    expect(notice({ tokenExpiresUtc: LATER })).toBeNull();
  });

  it('warns from 14 days before the end', () => {
    expect(notice({ tokenExpiresUtc: IN_14_DAYS })).toEqual({ key: 'mcp-client.token.ends-soon', dateUtc: IN_14_DAYS, expired: false });
    expect(notice({ tokenExpiresUtc: IN_14_DAYS, madeBySetup: true })?.key).toBe('mcp-client.token.ends-soon-setup');
  });

  it('says from the very end on that the token has expired, before everything else', () => {
    expect(notice({ tokenExpiresUtc: EXPIRED })).toEqual({ key: 'mcp-client.token.expired', dateUtc: EXPIRED, expired: true });
    expect(notice({ tokenExpiresUtc: EXPIRED, madeBySetup: true, tokenRenewalFailedUtc: FAILED })?.key).toBe('mcp-client.token.expired-setup');
  });

  it('names a failing renewal at once, also long before the end', () => {
    expect(notice({ tokenExpiresUtc: LATER, madeBySetup: true, tokenRenewalFailedUtc: FAILED })).toEqual({
      key: 'mcp-client.token.renewal-failed',
      dateUtc: FAILED,
      expired: false,
    });
  });

  it('is silent for a connection that is switched off', () => {
    expect(notice({ enabled: false, tokenExpiresUtc: EXPIRED, tokenRenewalFailedUtc: FAILED })).toBeNull();
  });
});
