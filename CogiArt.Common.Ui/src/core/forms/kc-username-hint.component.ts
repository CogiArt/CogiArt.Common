// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A visually hidden, read-only user name field, placed before a secret field so password managers know which account the field
 * belongs to: a form with a secret (a provider key, a mailbox password) passes its own identity, so the password manager never
 * mixes it up with the sign-in password. It is out of reach for the keyboard and for screen readers, has no binding and is never
 * sent to the API.
 * @param identity - The identity shown to the password manager, e.g. "api-key:openai"
 */
import { ChangeDetectionStrategy, Component, input } from '@angular/core';

@Component({
  selector: 'kc-username-hint',
  templateUrl: './kc-username-hint.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcUsernameHintComponent {
  readonly identity = input.required<string>();
}
