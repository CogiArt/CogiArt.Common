// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcFrameShellItem } from './kc-frame-shell-item.interface';

/** What an app wants drawn around its content. */
export interface KcFrameShell {
  readonly role: 'listen' | 'write' | 'conduct' | 'research' | null;
  readonly title: string;
  readonly path: string;
  /** The app's overview, where the symbol at the top left leads; empty when the app names none. */
  readonly startPath: string;
  readonly pages: readonly KcFrameShellItem[];
  readonly profilePath: string;
  readonly settingsPath: string;
  readonly footer: readonly KcFrameShellItem[];
  readonly search: { readonly placeholder: string; readonly value: string; readonly hidden: boolean } | null;
  readonly filter: { readonly label: string; readonly value: string; readonly hidden: boolean; readonly options: readonly { readonly value: string; readonly label: string }[] } | null;
  readonly bell: { readonly count: number; readonly problem: boolean } | null;
  readonly signOut: { readonly busy: boolean };
  /** Address of the profile picture the app shows in its rail; empty without one, absent from an app built before it was reported. */
  readonly profilePicture?: string;
}
