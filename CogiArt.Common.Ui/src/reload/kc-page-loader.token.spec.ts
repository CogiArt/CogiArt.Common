// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DOCUMENT } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { KC_PAGE_LOADER } from './kc-page-loader.token';

const ADDRESS = 'https://app.example.com/settings';

describe('KC_PAGE_LOADER', () => {
  const assign = vi.fn();
  const fetch = vi.fn<(url: string, init: RequestInit) => Promise<{ ok: boolean }>>();

  const loader = () => {
    TestBed.configureTestingModule({
      providers: [
        {
          provide: DOCUMENT,
          useValue: { baseURI: 'https://app.example.com/', defaultView: { location: { origin: 'https://app.example.com', assign }, fetch } },
        },
      ],
    });
    return TestBed.runInInjectionContext(() => TestBed.inject(KC_PAGE_LOADER));
  };

  beforeEach(() => vi.resetAllMocks());

  it('asks for the address itself, past the cache', async () => {
    fetch.mockResolvedValue({ ok: true });

    await expect(loader().reachable(ADDRESS)).resolves.toBe(true);
    expect(fetch).toHaveBeenCalledExactlyOnceWith(ADDRESS, { cache: 'no-store' });
  });

  it('is not reachable for an error answer or none', async () => {
    const pages = loader();
    fetch.mockResolvedValueOnce({ ok: false }).mockRejectedValueOnce(new TypeError('offline'));

    await expect(pages.reachable(ADDRESS)).resolves.toBe(false);
    await expect(pages.reachable(ADDRESS)).resolves.toBe(false);
  });

  it('loads an address in full', () => {
    loader().assign(ADDRESS);

    expect(assign).toHaveBeenCalledExactlyOnceWith(ADDRESS);
  });
});
