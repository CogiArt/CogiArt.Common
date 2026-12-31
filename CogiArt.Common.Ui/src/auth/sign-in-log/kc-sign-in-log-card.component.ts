// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Sign-ins": the sign-in log of the owner, the newest rows in one list, read only when asked, since reading it may take the own
 * proof. Above that list the events that matter, when the API answers them, in a list of their own. A row tells: when, what
 * happened, the outcome, the way of the sign-in, the device (platform and browser) and the client address; the row of the current
 * session is marked.
 * The API keeps the log for a limited time and never answers session ids. The line above the rows sends the reader of an unknown entry to
 * the place that holds the password: this app or the house. A row of a notice has no outcome and shows a device or an address only
 * when it carries one.
 * @param atOnce - Reads it as soon as the card is there, for a window that shows nothing else
 * @param givenUp - The proof for reading it was given up: no error, and a window around the card closes
 */
import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, input, OnInit, output, signal } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { catchError, Observable, of, throwError } from 'rxjs';
import { KcIconCommandDirective, KcTimestampPipe, LoadedResource } from '../../core';
import { LanguageService } from '../../language';
import { authFailure } from '../shared/auth-failure.helper';
import { AuthErrorKeys } from '../shared/auth-error-keys.constants';
import { AUTH_ICONS } from '../shared/auth-icons.constants';
import { DataAuthService } from '../shared/data-auth.service';
import { SessionStateService } from '../shared/session-state.service';
import { SignInEventPage } from '../shared/sign-in-event-page.interface';
import { SignInEvent } from '../shared/sign-in-event.interface';
import {
  SIGN_IN_EVENT_BROWSERS,
  SIGN_IN_EVENT_ACTION_CONFIRMED_KEY,
  SIGN_IN_EVENT_ACTION_CONFIRMED_KIND,
  SIGN_IN_EVENT_AI_SETTING_CHANGED_KEY,
  SIGN_IN_EVENT_AI_SETTING_CHANGED_KIND,
  SIGN_IN_EVENT_AI_ADDRESS_CHANGED_KEY,
  SIGN_IN_EVENT_AI_ADDRESS_CHANGED_KIND,
  SIGN_IN_EVENT_CLOUD_CONSENT_KEY,
  SIGN_IN_EVENT_CLOUD_CONSENT_KIND,
  SIGN_IN_EVENT_APP_CONNECTED_KEY,
  SIGN_IN_EVENT_APP_CONNECTED_KIND,
  SIGN_IN_EVENT_EMERGENCY_LINK_CREATED_KEY,
  SIGN_IN_EVENT_EMERGENCY_LINK_CREATED_KIND,
  SIGN_IN_EVENT_EMERGENCY_LINK_METHOD,
  SIGN_IN_EVENT_EMERGENCY_LINK_METHOD_KEY,
  SIGN_IN_EVENT_EMERGENCY_LINK_USED_KEY,
  SIGN_IN_EVENT_EMERGENCY_LINK_USED_KIND,
  SIGN_IN_EVENT_KIND_KEYS,
  SIGN_IN_EVENT_METHOD_KEYS,
  SIGN_IN_EVENT_NOTICE_READ_KEYS,
  SIGN_IN_EVENT_NOTICE_READ_KIND,
  SIGN_IN_EVENT_OTHER_KIND_KEY,
  SIGN_IN_EVENT_OUTCOME_KEYS,
  SIGN_IN_EVENT_PLATFORMS,
  SIGN_IN_EVENT_SHORTER_RETENTION_READ_END,
  SIGN_IN_EVENT_SHORTER_RETENTION_READ_KEY,
  SIGN_IN_EVENT_SHORTER_RETENTION_READ_KIND,
  SIGN_IN_EVENT_SIGN_IN_TAKEN_OVER_KEY,
  SIGN_IN_EVENT_SIGN_IN_TAKEN_OVER_KIND,
  SIGN_IN_EVENT_UNKNOWN_DEVICE_KEY,
} from '../shared/sign-in-event-keys.constants';

const DEVICE_SEPARATOR = ' · ';

@Component({
  selector: 'kc-sign-in-log-card',
  imports: [NgTemplateOutlet, TranslateModule, FaIconComponent, KcIconCommandDirective, KcTimestampPipe],
  templateUrl: './kc-sign-in-log-card.component.html',
  styleUrl: './kc-sign-in-log-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcSignInLogCardComponent implements OnInit {
  private readonly api = inject(DataAuthService);
  private readonly destroyRef = inject(DestroyRef);
  readonly atOnce = input(false);
  readonly givenUp = output<void>();
  protected readonly asked = signal(false);
  private readonly resource = new LoadedResource<SignInEventPage | null>(() => this.read(), null, this.destroyRef);
  protected readonly events = this.resource.value;
  protected readonly loading = this.resource.loading;
  protected readonly errorKey = this.resource.errorKey;
  protected readonly language = inject(LanguageService).language;
  protected readonly icons = AUTH_ICONS;
  private readonly session = inject(SessionStateService);
  protected readonly introKey = computed(() => (this.session.state()?.signInAtHouse === true ? 'auth.log.intro-house' : 'auth.log.intro'));
  ngOnInit(): void {
    if (this.atOnce()) this.show();
  }

  protected show(): void {
    this.asked.set(true);
    this.resource.load();
  }

  private read(): Observable<SignInEventPage | null> {
    return this.api.events().pipe(
      catchError((error: unknown) => {
        if (authFailure(error).errorKey !== AuthErrorKeys.PROOF_NEEDED) return throwError(() => error);
        this.asked.set(false);
        this.givenUp.emit();
        return of(null);
      }),
    );
  }

  protected kindKey(event: SignInEvent): string {
    if (event.kind === SIGN_IN_EVENT_APP_CONNECTED_KIND) return SIGN_IN_EVENT_APP_CONNECTED_KEY;
    if (event.kind === SIGN_IN_EVENT_ACTION_CONFIRMED_KIND) return SIGN_IN_EVENT_ACTION_CONFIRMED_KEY;
    if (event.kind === SIGN_IN_EVENT_AI_SETTING_CHANGED_KIND) return SIGN_IN_EVENT_AI_SETTING_CHANGED_KEY;
    if (event.kind === SIGN_IN_EVENT_CLOUD_CONSENT_KIND) return SIGN_IN_EVENT_CLOUD_CONSENT_KEY;
    if (event.kind === SIGN_IN_EVENT_AI_ADDRESS_CHANGED_KIND) return SIGN_IN_EVENT_AI_ADDRESS_CHANGED_KEY;
    if (event.kind === SIGN_IN_EVENT_EMERGENCY_LINK_CREATED_KIND) return SIGN_IN_EVENT_EMERGENCY_LINK_CREATED_KEY;
    if (event.kind === SIGN_IN_EVENT_EMERGENCY_LINK_USED_KIND) return SIGN_IN_EVENT_EMERGENCY_LINK_USED_KEY;
    if (event.kind === SIGN_IN_EVENT_SIGN_IN_TAKEN_OVER_KIND) return SIGN_IN_EVENT_SIGN_IN_TAKEN_OVER_KEY;
    if (this.isShorterRetentionRead(event)) return SIGN_IN_EVENT_SHORTER_RETENTION_READ_KEY;
    return SIGN_IN_EVENT_NOTICE_READ_KEYS[event.kind] ?? SIGN_IN_EVENT_KIND_KEYS[event.kind] ?? SIGN_IN_EVENT_OTHER_KIND_KEY;
  }

  protected kindParams(event: SignInEvent): { days?: number } {
    return this.isShorterRetentionRead(event) ? { days: event.kind - SIGN_IN_EVENT_SHORTER_RETENTION_READ_KIND } : {};
  }

  protected isNotice(event: SignInEvent): boolean {
    return event.kind >= SIGN_IN_EVENT_NOTICE_READ_KIND;
  }

  private isShorterRetentionRead(event: SignInEvent): boolean {
    return event.kind > SIGN_IN_EVENT_SHORTER_RETENTION_READ_KIND && event.kind < SIGN_IN_EVENT_SHORTER_RETENTION_READ_END;
  }

  protected outcomeKey(event: SignInEvent): string {
    return SIGN_IN_EVENT_OUTCOME_KEYS[event.outcome] ?? SIGN_IN_EVENT_OUTCOME_KEYS[1];
  }

  protected methodKey(event: SignInEvent): string | null {
    if (event.method === SIGN_IN_EVENT_EMERGENCY_LINK_METHOD) return SIGN_IN_EVENT_EMERGENCY_LINK_METHOD_KEY;
    return event.method === null ? null : (SIGN_IN_EVENT_METHOD_KEYS[event.method] ?? null);
  }

  protected device(event: SignInEvent): string | null {
    const parts = [SIGN_IN_EVENT_PLATFORMS[event.devicePlatform], SIGN_IN_EVENT_BROWSERS[event.deviceBrowser]].filter((part) => !!part);
    return parts.length === 0 ? null : parts.join(DEVICE_SEPARATOR);
  }

  protected readonly unknownDeviceKey = SIGN_IN_EVENT_UNKNOWN_DEVICE_KEY;
}