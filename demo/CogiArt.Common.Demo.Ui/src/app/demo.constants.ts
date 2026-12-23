// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The demo's own settings: the header its API requires on every write, the prefix of its browser storage keys and its name for
 * the library texts that name the app, the console notice of its microphone permission reset, the public address of its API (the base of the MCP connection examples), and the id of the speech settings
 * card its speech settings opener scrolls to.
 */
export const DEMO_REQUEST_HEADER = 'X-Kc-Demo-Request';
export const DEMO_REQUEST_HEADER_VALUE = '1';
export const DEMO_STORAGE_PREFIX = 'kc-demo.';
export const DEMO_APP_NAME = 'CogiArt Common Demo';
export const DEMO_MIC_PERMISSION_RESET_NOTICE =
  'Demo: the microphone permission would be reset here by the app (e.g. its desktop shell); a browser page cannot do it.';
export const DEMO_API_PUBLIC_URL = 'http://localhost:5180';
export const DEMO_SPEECH_SETTINGS_CARD_ID = 'demo-speech-settings-card';
export const DEMO_PAGE_PARAM = 'page';
export const DEMO_HOUSE_BAR_PAGE = 'house-bar';
export const DEMO_SIGNED_OUT_PATH = '/signed-out';
