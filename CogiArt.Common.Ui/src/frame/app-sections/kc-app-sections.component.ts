// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The outline of the settings and profile page, in the same order in every app: the section of all apps, then one place per
 * installed app. The own app shows its section in full; every other app the client shell lists is one row that opens its
 * section there at the same height. Without the shell there are no rows and the first section is called "General". After "Try again"
 * the focus goes to the row's open button, or a still silent app is announced. A section named in the address is shown as soon as
 * it is listed. With the shared part in the house (KcHouseNavService.shared), and always inside a frame around several apps, only the own section is shown; the focus stays where it is while a modal is open. A jump refused for unsaved input that no toast could say is shown
 * above the sections.
 * @param page - Which page this is
 * @param role - Role of this app
 * @param kcSectionAll - Projected content for all apps; without it the settings page points to the profile
 * @param kcSectionOwn - Projected content of this app's own section
 */
import { DOCUMENT, NgComponentOutlet, NgTemplateOutlet } from '@angular/common';
import {
  afterNextRender,
  afterRenderEffect,
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  ElementRef,
  inject,
  Injector,
  input,
  signal,
  Type,
} from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { faAngleRight } from '@fortawesome/free-solid-svg-icons';
import { TranslateModule } from '@ngx-translate/core';
import { isKcShellAppRole, KC_APP_NAME, KcShellBridgeService, KcShellMessageType, KcShellRole, KcShellRoleName, KcShellRoleState } from '../../core';
import { kcBarRoleStyle } from '../../bar/kc-bar-role-style.helper';
import { KcSectionHeaderComponent } from '../section-header/kc-section-header.component';
import { KcHouseNavService } from '../house/kc-house-nav.service';
import { KC_FRAME_OUTSIDE } from '../outside/kc-frame-outside.token';
import { KcPositionKeeper } from './kc-position-keeper';
import { kcSectionId, kcSectionKeyOf } from './kc-section-address.helper';
import { KcSectionEntry } from './kc-section-entry.interface';
import { KcSectionJumpService } from './kc-section-jump.service';
import { KcSectionKey } from './kc-section-key.type';
import { KcSectionPage } from './kc-section-page.type';
import { KC_SECTIONS_CONFIG } from './kc-sections-config.token';
import {
  KC_SECTION_ALL_APPS,
  KC_SECTION_DEFAULT_PATHS,
  KC_SECTION_OPEN_PAGE_PARAM,
  KC_SECTION_OPEN_PATH,
  KC_SECTION_OPEN_ROLE_PARAM,
  KC_SECTION_OPEN_TOP_PARAM,
  KC_SECTION_ROLE_ORDER,
  KC_SECTION_SETTINGS_PAGE,
  KC_SECTION_UNAVAILABLE,
} from './kc-sections.constants';

const EDITABLE = 'input, textarea, select, [contenteditable]';
const OPEN_MODAL = 'ngb-modal-window, [aria-modal="true"]';

@Component({
  selector: 'kc-app-sections',
  imports: [NgComponentOutlet, NgTemplateOutlet, RouterLink, TranslateModule, FaIconComponent, KcSectionHeaderComponent],
  templateUrl: './kc-app-sections.component.html',
  styleUrl: './kc-app-sections.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcAppSectionsComponent {
  readonly page = input.required<KcSectionPage>();
  readonly role = input.required<KcShellRoleName>();

  private readonly bridge = inject(KcShellBridgeService);
  private readonly jumps = inject(KcSectionJumpService);
  private readonly config = inject(KC_SECTIONS_CONFIG);
  private readonly appName = inject(KC_APP_NAME, { optional: true }) ?? '';
  private readonly document = inject(DOCUMENT);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private readonly injector = inject(Injector);
  private readonly fragment = toSignal(inject(ActivatedRoute).fragment, { initialValue: null });
  private keeper: KcPositionKeeper | null = null;
  private retried: KcShellRoleName | null = null;
  private shownFragment: string | null = null;

  protected readonly allApps = KC_SECTION_ALL_APPS;
  protected readonly settingsPage = KC_SECTION_SETTINGS_PAGE;
  protected readonly angleRight = faAngleRight;
  protected readonly sectionId = kcSectionId;
  protected readonly inShell = this.bridge.listening;
  protected readonly framed = inject(KC_FRAME_OUTSIDE, { optional: true }) !== null;
  /** Once the shared part is in the house, it and the other apps live there, so only the own part is shown here. */
  protected readonly withHouse = this.framed ? signal(true).asReadonly() : inject(KcHouseNavService).shared;
  protected readonly failure = signal<{ readonly role: KcShellRoleName; readonly reason: string | null } | null>(null);
  protected readonly refused = this.jumps.refused;
  protected readonly stillSilent = signal<string | null>(null);
  protected readonly profilePath = this.config.paths?.profile ?? KC_SECTION_DEFAULT_PATHS.profile;
  protected readonly entries = computed<readonly KcSectionEntry[]>(() => {
    const listed = this.inShell() ? (this.bridge.roles() ?? []) : [];
    return KC_SECTION_ROLE_ORDER.flatMap((role) => {
      const app = listed.find((entry) => entry.role === role);
      const own = role === this.role();
      if (!own && (app === undefined || this.withHouse())) return [];
      return [{ role, name: app?.name ?? this.appName, own, silent: !own && app?.state === KcShellRoleState.SILENT }];
    });
  });

  constructor() {
    this.jumps.start();
    const forget = this.bridge.onMessage((message) => {
      if (message.type === KcShellMessageType.OPEN_RESULT && isKcShellAppRole(message.role)) this.failure.set({ role: message.role, reason: message.reason });
      if (message.type === KcShellMessageType.ROLES) this.answerRetry(message.roles);
    });
    inject(DestroyRef).onDestroy(() => {
      forget();
      this.keeper?.stop();
      this.jumps.dismissRefused();
    });
    afterRenderEffect(() => {
      const fragment = this.fragment();
      const section = kcSectionKeyOf(fragment);
      this.entries();
      if (section === null) this.shownFragment = null;
      else if (fragment !== this.shownFragment && this.show(section, null)) this.shownFragment = fragment;
    });
    afterRenderEffect(() => {
      const jump = this.jumps.pending();
      if (jump === null || jump.page !== this.page()) return;
      this.jumps.take(jump);
      this.show(jump.section, jump.top);
    });
  }

  protected roleIcon(role: KcShellRoleName): Type<unknown> {
    return kcBarRoleStyle(role).icon;
  }

  protected failureKey(reason: string | null): string {
    return reason === KC_SECTION_UNAVAILABLE ? 'frame.sections-failed-unavailable' : 'frame.sections-failed';
  }

  protected open(role: KcShellRoleName, row: HTMLElement): void {
    this.keeper?.stop();
    this.failure.set(null);
    const height = this.document.defaultView?.innerHeight ?? 0;
    const top = Math.min(Math.max(Math.round(row.getBoundingClientRect().top), 0), height);
    this.bridge.navigate(
      `${KC_SECTION_OPEN_PATH}?${KC_SECTION_OPEN_ROLE_PARAM}=${role}&${KC_SECTION_OPEN_PAGE_PARAM}=${this.page()}&${KC_SECTION_OPEN_TOP_PARAM}=${top}`,
    );
  }

  protected retry(role: KcShellRoleName): void {
    this.failure.set(null);
    this.stillSilent.set(null);
    this.retried = role;
    this.bridge.requestRoles();
  }

  private answerRetry(roles: readonly KcShellRole[]): void {
    const wanted = this.retried;
    const retried = roles.find((entry) => entry.role === wanted);
    if (wanted === null || retried === undefined) return;
    this.retried = null;
    if (retried.state === KcShellRoleState.SILENT) {
      this.stillSilent.set(retried.name);
      return;
    }
    afterNextRender(
      () => {
        const active = this.document.activeElement;
        if (active !== null && active !== this.document.body) return;
        this.host.querySelector<HTMLElement>(`#${kcSectionId(wanted)} .kc-sections-open`)?.focus();
      },
      { injector: this.injector },
    );
  }

  private show(section: KcSectionKey, top: number | null): boolean {
    const block = this.host.querySelector<HTMLElement>(`#${kcSectionId(section)}`);
    if (block === null) return false;
    const heading = block.querySelector<HTMLElement>('h2') ?? block;
    this.keeper?.stop();
    this.keeper = new KcPositionKeeper(heading, this.host, top);
    this.keeper.start();
    if (this.document.querySelector(OPEN_MODAL) !== null || this.document.activeElement?.matches(EDITABLE)) return true;
    heading.tabIndex = -1;
    heading.focus({ preventScroll: true });
    return true;
  }
}
