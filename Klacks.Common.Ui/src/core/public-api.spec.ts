// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import * as core from './index';

const MOVED_TO_SECONDARY_ENTRIES = [
  'KcPasswordInputComponent',
  'KcUsernameHintComponent',
  'KcConfirmDialogComponent',
  'KC_CONFIRM_DIALOG_TITLE_ID',
  'KC_DIALOG_OPENER',
  'KC_LARGE_DIALOG',
  'openKcDialog',
];

describe('public API of @klacks/common/core', () => {
  const exported = core as Readonly<Record<string, unknown>>;

  it('exports ExplanationStateService, so an app can open or close an explanation of its own pages', () => {
    expect(exported['ExplanationStateService']).toBeDefined();
  });

  it('re-exports nothing of @klacks/common/core/forms and @klacks/common/core/dialog (tree-shaking of the first bundle)', () => {
    expect(MOVED_TO_SECONDARY_ENTRIES.filter((name) => name in exported)).toEqual([]);
  });
});
