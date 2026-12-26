// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Between the JSON of the API (byte fields in base64url) and the browser's WebAuthn calls. The user check (PIN, finger, face) is
 * always required.
 */
export function toBase64Url(bytes: ArrayBuffer | Uint8Array): string {
  const array = bytes instanceof Uint8Array ? bytes : new Uint8Array(bytes);
  const base64 = btoa(Array.from(array, (byte) => String.fromCharCode(byte)).join(''));
  return base64.replaceAll('+', '-').replaceAll('/', '_').replaceAll('=', '');
}

export function fromBase64Url(text: string): Uint8Array<ArrayBuffer> {
  const binary = atob(text.replaceAll('-', '+').replaceAll('_', '/'));
  return Uint8Array.from(binary, (char) => char.charCodeAt(0));
}

type Descriptor = { id: string } & Record<string, unknown>;

const descriptors = (list: unknown): PublicKeyCredentialDescriptor[] =>
  ((list ?? []) as Descriptor[]).map((entry) => ({ ...entry, id: fromBase64Url(entry.id) }) as unknown as PublicKeyCredentialDescriptor);

export function requestOptions(options: Record<string, unknown>): PublicKeyCredentialRequestOptions {
  return {
    ...options,
    challenge: fromBase64Url(options['challenge'] as string),
    allowCredentials: descriptors(options['allowCredentials']),
    userVerification: 'required',
  } as PublicKeyCredentialRequestOptions;
}

export function creationOptions(options: Record<string, unknown>): PublicKeyCredentialCreationOptions {
  const user = options['user'] as Descriptor;
  return {
    ...options,
    challenge: fromBase64Url(options['challenge'] as string),
    user: { ...user, id: fromBase64Url(user.id) },
    excludeCredentials: descriptors(options['excludeCredentials']),
    authenticatorSelection: { ...(options['authenticatorSelection'] as object | undefined), userVerification: 'required' },
  } as unknown as PublicKeyCredentialCreationOptions;
}

const common = (credential: PublicKeyCredential) => ({
  id: credential.id,
  rawId: toBase64Url(credential.rawId),
  type: credential.type,
  clientExtensionResults: credential.getClientExtensionResults(),
});

export function assertionJson(credential: PublicKeyCredential): Record<string, unknown> {
  const response = credential.response as AuthenticatorAssertionResponse;
  return {
    ...common(credential),
    response: {
      authenticatorData: toBase64Url(response.authenticatorData),
      clientDataJSON: toBase64Url(response.clientDataJSON),
      signature: toBase64Url(response.signature),
      userHandle: response.userHandle === null ? null : toBase64Url(response.userHandle),
    },
  };
}

export function attestationJson(credential: PublicKeyCredential): Record<string, unknown> {
  const response = credential.response as AuthenticatorAttestationResponse;
  return {
    ...common(credential),
    response: { attestationObject: toBase64Url(response.attestationObject), clientDataJSON: toBase64Url(response.clientDataJSON) },
  };
}
