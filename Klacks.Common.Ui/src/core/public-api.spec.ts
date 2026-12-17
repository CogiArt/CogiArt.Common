// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import * as core from './index';

describe('public API of @klacks/common/core', () => {
  const exported = core as Readonly<Record<string, unknown>>;

  it('exports ExplanationStateService, so an app can open or close an explanation of its own pages', () => {
    expect(exported['ExplanationStateService']).toBeDefined();
  });
});
