// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The one list of pages that can be shown on request, by the role of the app and a fixed name: the frame of the house, the web
 * frame and the client's frame all turn a name into an address here, and no address ever travels. The server's list of names
 * (KcShownPages) is the same; a test of the library holds the two together.
 * @param KC_SHOWN_APPS - The path of each app inside a frame, by its role
 * @param KC_SHOWN_PAGES - The address inside the app of each name
 */
import { KcShellRoleName } from './kc-shell-role-name.type';

export const KC_SHOWN_APPS: Readonly<Record<KcShellRoleName, string>> = { listen: 'auditus', write: 'dictor', conduct: 'ratio', research: 'visus' };

export const KC_SHOWN_PAGES: Readonly<Record<KcShellRoleName, Readonly<Record<string, string>>>> = {
  listen: { overview: 'dashboard', notes: 'notes', messages: 'messages', mailboxes: 'mailboxes', settings: 'settings', profile: 'profile' },
  write: { overview: 'overview', drafts: 'drafts', filed: 'filed', settings: 'settings', profile: 'profile' },
  conduct: {
    overview: 'overview',
    memory: 'memory',
    settings: 'settings',
    'settings-ai': 'settings?section=ai',
    'settings-apps': 'settings?section=app-link',
    'settings-speech': 'settings?section=speech',
    'about-me': 'profile',
    profile: 'profile',
  },
  research: { overview: 'overview', ask: 'ask', settings: 'settings', profile: 'profile' },
};
