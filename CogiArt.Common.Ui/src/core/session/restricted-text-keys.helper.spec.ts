// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { errorKeyFor } from '../error-key.helper';
import { HttpStatus } from '../http-status.constants';
import { kcSourceCardTitleKey } from '../linked/kc-source-card-title.helper';
import { KcSessionKindValue } from './kc-session-kind.constants';
import { kcSessionKind } from './kc-session-kind.state';
import { KcSessionKind } from './kc-session-kind.type';
import { KcSessionRestrictionService } from './kc-session-restriction.service';
import { restrictedBannerKey } from './restricted-text-keys.helper';

describe('the texts by the kind of the session', () => {
  afterEach(() => TestBed.resetTestingModule());

  it.each<[KcSessionKind, string, string, string]>([
    [KcSessionKindValue.OWN, 'errors.recovery-restricted', 'frame.session-restricted', 'app-link.source.title'],
    [KcSessionKindValue.HOUSE, 'errors.recovery-restricted-house', 'frame.session-restricted', 'app-link.source.title-house'],
    [
      KcSessionKindValue.EMERGENCY_LINK,
      'errors.recovery-restricted-emergency-link',
      'frame.session-restricted-emergency-link',
      'app-link.source.title-house',
    ],
  ])('%s gives the reason %s, the line %s and the card %s', (kind, error, banner, card) => {
    TestBed.inject(KcSessionRestrictionService).setKind(kind);

    expect(errorKeyFor(HttpStatus.RECOVERY_RESTRICTED, {})).toBe(error);
    expect(restrictedBannerKey()).toBe(banner);
    expect(kcSourceCardTitleKey()).toBe(card);
  });

  it('is taken back when the app ends', () => {
    TestBed.inject(KcSessionRestrictionService).setKind(KcSessionKindValue.EMERGENCY_LINK);

    TestBed.resetTestingModule();

    expect(kcSessionKind()).toBe(KcSessionKindValue.OWN);
  });
});
