// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The routes of the library that demand an own proof, by the action whose words the dialog shows. A test of the API reads this
 * file and fails for a demanding route that is missing here.
 */
import { KC_OWN_PROOF_ACTIONS } from './kc-own-proof-actions.constants';

export const KC_OWN_PROOF_ROUTES: Readonly<Record<keyof typeof KC_OWN_PROOF_ACTIONS, readonly string[]>> = {
  appCode: ['POST api/app-link/codes'],
  appShare: ['POST api/app-link/clients/{clientId:guid}/shared-settings'],
  appMask: ['POST api/app-link/clients/{clientId:guid}/masking'],
  appMaskStop: ['DELETE api/app-link/clients/{clientId:guid}/masking'],
  appSignIn: ['PUT api/app-link/clients/{clientId:guid}/sign-in'],
  appFresh: ['POST api/app-link/sign-in/approve-fresh'],
  appRevoke: ['DELETE api/app-link/clients/{clientId:guid}'],
  sourceConnect: ['POST api/app-link/source'],
  sourceApply: ['POST api/app-link/source/apply'],
  sourceConfirmHost: ['POST api/app-link/source/confirm-host'],
  providerAdd: ['POST api/llm/providers'],
  providerUpdate: ['PUT api/llm/providers/{providerId}'],
  providerDelete: ['DELETE api/llm/providers/{providerId}'],
  mcpTokenCreate: ['POST api/mcp/tokens'],
  mcpTokenRevoke: ['DELETE api/mcp/tokens/{tokenId:guid}'],
  connectionAdd: ['POST api/mcp-client/connections'],
  connectionUpdate: ['PUT api/mcp-client/connections/{connectionId:guid}', 'PUT api/mcp-client/connections/{connectionId:guid}/endpoint'],
  connectionSecret: ['PUT api/mcp-client/connections/{connectionId:guid}/token'],
  connectionDelete: ['DELETE api/mcp-client/connections/{connectionId:guid}'],
  toolPolicy: ['PUT api/mcp-client/tools/{toolId:guid}/policy'],
  devicePair: ['POST api/devices/pairing-code'],
  totpStart: ['POST api/session/totp/enrolment'],
  totpDisable: ['POST api/session/totp/disable'],
  recoveryCodes: ['POST api/session/recovery-codes'],
  passkeyAdd: ['POST api/session/passkeys/options'],
  passkeyRemove: ['DELETE api/session/passkeys/{id:guid}'],
  signInLog: ['POST api/session/events'],
  passwordChange: ['POST api/session/password'],
};

/** Demanding routes the library's pages never call: no words for them until a caller exists. The password page is the app's. */
export const KC_OWN_PROOF_ROUTES_WITHOUT_CALLER: readonly string[] = ['POST api/app-link/source/adopt'];
