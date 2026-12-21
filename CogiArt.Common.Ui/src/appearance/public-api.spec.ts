// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import * as card from './card';
import * as appearance from './index';

describe('public API of @cogiart/common/appearance', () => {
  const exported = appearance as Readonly<Record<string, unknown>>;

  it('exports the preference services an app starts at once', () => {
    expect(exported['PreferenceSyncService']).toBeDefined();
  });

  it('re-exports nothing of @cogiart/common/appearance/card (the card is loaded lazily)', () => {
    expect(['AppearanceCardComponent'].filter((name) => name in exported)).toEqual([]);
  });

  it('offers the card through @cogiart/common/appearance/card', () => {
    expect(card.AppearanceCardComponent).toBeDefined();
  });
});