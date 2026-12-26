// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** What a passkey proof of one request is bound to, and the header that carries it. */
import { HttpRequest } from '@angular/common/http';
import { OWN_PROOF_SCHEME } from '../own-proof/kc-own-proof.constants';
import { KcPasskeyAssertion } from './kc-passkey-assertion.interface';
import { toBase64Url } from './kc-passkey-codec.helper';

export const PASSKEY_HEADER_MAX = 6144;

/** The path with its query, as the server receives it. */
export function proofPath(request: HttpRequest<unknown>): string {
  const url = new URL(request.urlWithParams, document.baseURI);
  return `${url.pathname}${url.search}`;
}

/** Whether the bytes of the body can be known before they are sent. */
export function canBindBody(request: HttpRequest<unknown>): boolean {
  return !(request.serializeBody() instanceof FormData);
}

/** base64url SHA-256 of exactly the bytes that are sent, null without a body. */
export async function bodySha256(request: HttpRequest<unknown>): Promise<string | null> {
  const body = request.serializeBody();
  if (body === null) return null;
  const bytes =
    body instanceof ArrayBuffer ? body : body instanceof Blob ? await body.arrayBuffer() : new TextEncoder().encode(String(body));
  return toBase64Url(await crypto.subtle.digest('SHA-256', bytes));
}

/** Null when the server would refuse the header as too long. */
export function passkeyHeaderValue(passkey: KcPasskeyAssertion): string | null {
  const value = `${OWN_PROOF_SCHEME} ${toBase64Url(new TextEncoder().encode(JSON.stringify({ passkey })))}`;
  return value.length > PASSKEY_HEADER_MAX ? null : value;
}
