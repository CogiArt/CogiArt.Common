// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What a proof needs on its way: the header value (base64url of the UTF-8 JSON) and the rule that it only ever goes to the page's
 * own origin.
 * @param url - The address of the request, relative or absolute
 */
import { KcOwnProof } from './kc-own-proof.interface';
import { OWN_PROOF_SCHEME } from './kc-own-proof.constants';

export function ownProofHeaderValue(proof: KcOwnProof): string {
  const bytes = new TextEncoder().encode(JSON.stringify(proof));
  const base64 = btoa(Array.from(bytes, (byte) => String.fromCharCode(byte)).join(''));
  return `${OWN_PROOF_SCHEME} ${base64.replaceAll('+', '-').replaceAll('/', '_').replaceAll('=', '')}`;
}

export function isOwnOrigin(url: string): boolean {
  return new URL(url, document.baseURI).origin === new URL(document.baseURI).origin;
}
