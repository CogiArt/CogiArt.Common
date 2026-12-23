// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import * as explanation from './explanation';
import * as icons from './icons';
import * as core from './index';

const MOVED_TO_SECONDARY_ENTRIES = [
  'KcPasswordInputComponent',
  'KcUsernameHintComponent',
  'KcConfirmDialogComponent',
  'KC_CONFIRM_DIALOG_TITLE_ID',
  'KC_DIALOG_OPENER',
  'KC_LARGE_DIALOG',
  'openKcDialog',
  'KcExplanationComponent',
  'KcIconStarComponent',
];

describe('public API of @cogiart/common/core', () => {
  const exported = core as Readonly<Record<string, unknown>>;

  it('exports ExplanationStateService, so an app can open or close an explanation of its own pages', () => {
    expect(exported['ExplanationStateService']).toBeDefined();
  });

  it('exports the shell detection, so an app page knows it is hosted inside the client shell', () => {
    expect(exported['KcShellHostService']).toBeDefined();
    expect(exported['kcShellContract']).toBeDefined();
    expect(exported['KC_SHELL_MARKER']).toBeDefined();
  });

  it('keeps the parsing and the reserved addresses of the shell to itself', () => {
    expect(['parseShellMessage', 'KC_SHELL_LISTEN_PATH', 'KC_SHELL_ROLES_PATH'].filter((name) => name in exported)).toEqual([]);
  });

  it('exports the refusal of held keys, so an app can guard its own confirmations', () => {
    expect(exported['KcRefuseHeldKeyDirective']).toBeDefined();
  });

  it('re-exports nothing of its secondary entries forms, dialog, explanation and icons (tree-shaking of the first bundle)', () => {
    expect(MOVED_TO_SECONDARY_ENTRIES.filter((name) => name in exported)).toEqual([]);
  });

  it('offers the explanation and the star icon through @cogiart/common/core/explanation and @cogiart/common/core/icons', () => {
    expect(explanation.KcExplanationComponent).toBeDefined();
    expect(icons.KcIconStarComponent).toBeDefined();
  });
});
