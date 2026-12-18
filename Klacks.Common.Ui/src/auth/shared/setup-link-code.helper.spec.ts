// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { takeSetupLinkCode } from './setup-link-code.helper';

const fakeLocation = (hash: string): Location => ({ hash, pathname: '/setup', search: '?x=1' }) as Location;

describe('takeSetupLinkCode', () => {
  it('takes the code from the fragment and removes the fragment from the address and the history entry', () => {
    const replaceState = vi.fn();
    const history = { state: { a: 1 }, replaceState } as unknown as History;

    expect(takeSetupLinkCode(fakeLocation('#code=ABCD-EFGH'), history)).toBe('ABCD-EFGH');
    expect(replaceState).toHaveBeenCalledWith({ a: 1 }, '', '/setup?x=1');
  });

  it('leaves an address without a code alone', () => {
    const replaceState = vi.fn();
    const history = { state: null, replaceState } as unknown as History;

    expect(takeSetupLinkCode(fakeLocation(''), history)).toBeNull();
    expect(takeSetupLinkCode(fakeLocation('#section'), history)).toBeNull();
    expect(replaceState).not.toHaveBeenCalled();
  });
});