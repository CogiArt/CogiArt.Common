// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcShellHandOverModeName } from './kc-shell-hand-over-mode.type';
import { KcShellNavItem } from './kc-shell-nav-item.interface';
import { KcShellPlaceName } from './kc-shell-place-name.type';
import { KcShellRoleName } from './kc-shell-role-name.type';
import { KcShellRole } from './kc-shell-role.interface';
import { KcShellRun } from './kc-shell-run.interface';
import { KcShellSignInModeName } from './kc-shell-sign-in-mode.type';

export type KcShellMessage =
  | { readonly type: 'roles'; readonly self: KcShellPlaceName | null; readonly roles: readonly KcShellRole[] }
  | {
      readonly type: 'handover';
      readonly id: string;
      readonly from: KcShellRoleName | null;
      readonly mode: KcShellHandOverModeName;
      readonly provenOnThisPc: boolean;
      readonly runs: readonly KcShellRun[];
    }
  | { readonly type: 'handover-commit'; readonly id: string }
  | { readonly type: 'handover-result'; readonly id: string; readonly status: 'taken' | 'refused'; readonly reason: string | null }
  | { readonly type: 'folded' }
  /** To the window of a frame: show this page of the one list; the role stays. */
  | { readonly type: 'show'; readonly role: KcShellRoleName; readonly page: string }
  | { readonly type: 'show-result'; readonly role: string | null; readonly page: string | null; readonly status: 'shown' | 'refused'; readonly reason: string | null }
  | { readonly type: 'front'; readonly role: KcShellRoleName }
  | { readonly type: 'microphone'; readonly on: boolean; readonly withinMs: number }
  | { readonly type: 'sign-in-request'; readonly ref: string; readonly from: KcShellRoleName | null; readonly mode: KcShellSignInModeName; readonly request: string; readonly origin?: string }
  | { readonly type: 'sign-in-result'; readonly status: 'done'; readonly release: string }
  | { readonly type: 'sign-in-result'; readonly status: 'signed-out' | 'refused' }
  | { readonly type: 'sign-in-result'; readonly status: 'failed'; readonly reason: string | null }
  | { readonly type: 'signed-out'; readonly ref: string }
  | { readonly type: 'confirm-result'; readonly id: string; readonly status: string }
  | { readonly type: 'nav'; readonly role: KcShellRoleName | (string & {}) | null; readonly page: 'settings' | 'profile'; readonly items: readonly KcShellNavItem[] }
  | { readonly type: 'nav-open'; readonly id: string }
  | { readonly type: 'appearance'; readonly theme: string; readonly language: string }
  | { readonly type: 'open'; readonly page: 'settings' | 'profile'; readonly section: KcShellRoleName | null; readonly top: number }
  | { readonly type: 'open'; readonly page: 'item'; readonly section: KcShellRoleName | null; readonly item: string }
  /** To the text window of a frame (contract 2 §11.2): the wire says `open` too, but names a `role` and no section. */
  | { readonly type: 'frame-open'; readonly role: KcShellRoleName; readonly page: 'start' | 'settings' | 'profile' }
  | { readonly type: 'frame-open'; readonly role: KcShellRoleName; readonly page: 'item'; readonly item: string }
  | { readonly type: 'open-result'; readonly role: KcShellPlaceName | null; readonly status: 'failed'; readonly reason: string | null }
  | { readonly type: 'switch-result'; readonly to: KcShellRoleName | null; readonly status: 'failed'; readonly reason: string | null };
