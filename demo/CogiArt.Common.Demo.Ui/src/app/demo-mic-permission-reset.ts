// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The demo's reset of the microphone permission (KC_MIC_PERMISSION_RESET). A browser page cannot reset its own permission; a
 * desktop shell such as WebView2 can. The demo only writes a notice to the console, so the microphone test shows the action
 * and runs its check again afterwards.
 */
import { DEMO_MIC_PERMISSION_RESET_NOTICE } from './demo.constants';

export const demoMicPermissionReset = (): Promise<void> => {
  console.warn(DEMO_MIC_PERMISSION_RESET_NOTICE);
  return Promise.resolve();
};
