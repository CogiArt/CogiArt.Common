// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import * as frameApi from './index';
import type { KcFrameFilterOption, KcFrameLink, KcFramePage } from './index';

const INTENDED_RUNTIME_EXPORTS = [
  'KC_ELSEWHERE_INTERVAL_MS',
  'KcElsewhereService',
  'KC_FOLD_ALL_EVENT',
  'KC_FRAME_BADGE_LIMIT',
  'KC_FRAME_FIXED_PAGE',
  'KC_FRAME_MAIN_ID',
  'KC_FRAME_NOTIFICATIONS_PANEL_ID',
  'KC_HELD_ON_APP_SWITCH',
  'KC_NAV_GENERAL_SYMBOL',
  'KC_NAV_SYMBOLS',
  'KcHouseNavService',
  'KC_SECTIONS_CONFIG',
  'KcAppFrameComponent',
  'KcAppSectionsComponent',
  'KcSectionJumpService',
  'kcSectionId',
  'kcSectionKeyOf',
  'kcSectionPath',
  'KcIconBookOpenComponent',
  'KcIconChatComponent',
  'KcIconFilterComponent',
  'KcIconNotesComponent',
  'KcIconNotificationComponent',
  'KcIconRefreshComponent',
  'KcIconSettingComponent',
  'KcIconSignOutComponent',
  'KcIconTrayComponent',
  'KcIconUserComponent',
  'KcItemJumpService',
  'KcNoteCardComponent',
  'KcOpensElsewhereDirective',
  'KcOwnPageNoteComponent',
  'KcPageTitleComponent',
  'KcSectionHeaderComponent',
  'KcSettingsCardComponent',
  'kcUnsavedInputGuard',
  'KC_FRAME_CONTRACT_VERSION',
  'KC_FRAME_HOST_PROPERTY',
  'KC_FRAME_OUTSIDE',
  'KcFrontService',
  'kcStartApp',
  'kcFrameUrl',
  'KcOuterFrameComponent',
  'KcOuterBarComponent',
  'KcOuterPanelComponent',
  'KcFrameFrontService',
  'KcAppLoaderService',
  'KC_FRAME_IMPORT',
  'KcToastNotifier',
  'KcToastService',
  'KcToastsComponent',
];

describe('public API of @cogiart/common/frame', () => {
  it('exports exactly the intended runtime symbols', () => {
    expect(Object.keys(frameApi).sort()).toEqual([...INTENDED_RUNTIME_EXPORTS].sort());
  });

  it('exports the input types of the frame', () => {
    const page: KcFramePage = { id: 'a', path: '/a', label: 'A', icon: frameApi.KcIconNotesComponent };
    const option: KcFrameFilterOption = { value: 'x', label: 'X' };
    const link: KcFrameLink = { id: 'l', label: 'L', path: '/l' };
    expect([page.id, option.value, link.id]).toEqual(['a', 'x', 'l']);
  });
});
