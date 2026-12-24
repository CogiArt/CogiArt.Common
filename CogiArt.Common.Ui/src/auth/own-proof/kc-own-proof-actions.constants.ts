// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** Every action of the library that may ask for an own proof, with the words the dialog shows for it. */
export const KC_OWN_PROOF_ACTIONS = {
  appCode: { text: 'auth.proof.action.app-code', button: 'auth.proof.button.app-code' },
  appShare: { text: 'auth.proof.action.app-share', button: 'auth.proof.button.app-share' },
  appSignIn: { text: 'auth.proof.action.app-sign-in', button: 'auth.proof.button.app-sign-in' },
  appFresh: { text: 'auth.proof.action.app-fresh', button: 'auth.proof.button.app-fresh', hint: 'auth.proof.hint-app-fresh' },
  appRevoke: { text: 'auth.proof.action.app-revoke', button: 'auth.proof.button.app-revoke' },
  sourceConnect: { text: 'auth.proof.action.source-connect', button: 'auth.proof.button.source-connect' },
  sourceApply: { text: 'auth.proof.action.source-apply', button: 'auth.proof.button.source-apply' },
  sourceConfirmHost: { text: 'auth.proof.action.source-confirm-host', button: 'auth.proof.button.source-confirm-host' },
  providerAdd: { text: 'auth.proof.action.provider-add', button: 'auth.proof.button.provider-add' },
  providerUpdate: { text: 'auth.proof.action.provider-update', button: 'auth.proof.button.provider-update' },
  providerDelete: { text: 'auth.proof.action.provider-delete', button: 'auth.proof.button.provider-delete' },
  mcpTokenCreate: { text: 'auth.proof.action.mcp-token-create', button: 'auth.proof.button.mcp-token-create' },
  mcpTokenRevoke: { text: 'auth.proof.action.mcp-token-revoke', button: 'auth.proof.button.mcp-token-revoke' },
  connectionAdd: { text: 'auth.proof.action.connection-add', button: 'auth.proof.button.connection-add' },
  connectionUpdate: { text: 'auth.proof.action.connection-update', button: 'auth.proof.button.connection-update' },
  connectionSecret: { text: 'auth.proof.action.connection-secret', button: 'auth.proof.button.connection-secret' },
  connectionDelete: { text: 'auth.proof.action.connection-delete', button: 'auth.proof.button.connection-delete' },
  toolPolicy: { text: 'auth.proof.action.tool-policy', button: 'auth.proof.button.tool-policy' },
  devicePair: { text: 'auth.proof.action.device-pair', button: 'auth.proof.button.device-pair' },
  totpStart: { text: 'auth.proof.action.totp-start', button: 'auth.proof.button.totp-start' },
  totpDisable: { text: 'auth.proof.action.totp-disable', button: 'auth.proof.button.totp-disable' },
  recoveryCodes: { text: 'auth.proof.action.recovery-codes', button: 'auth.proof.button.recovery-codes' },
  passwordChange: { text: 'auth.proof.action.password-change', button: 'auth.proof.button.password-change' },
} as const;
