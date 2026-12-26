// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The frame drawn once around several apps: header with the app switcher, the pages of the app in front, profile, settings and
 * footer. What it shows comes as plain data from the app in front (KcFrameShell); what the person does goes back as a
 * KcFrameAction. Addresses are those of the frame: the app's id before the app's own path. The footer is the same everywhere:
 * the frame's own legal links, then the app's link to its source code (or, while the app shows none, the one the frame
 * knows). Signed out, search and filter keep their room unseen.
 */
import { ChangeDetectionStrategy, Component, computed, effect, input, output, signal, untracked } from '@angular/core';
import { NgComponentOutlet } from '@angular/common';
import { kcBarRoleStyle } from '../../bar/kc-bar-role-style.helper';
import { NgbTooltip } from '@ng-bootstrap/ng-bootstrap';
import { KcAppFrameComponent } from '../kc-app-frame.component';
import { KC_NAV_GENERAL_SYMBOL, KC_NAV_SYMBOLS } from '../house/kc-nav-symbols.constants';
import { KcFramePage } from '../kc-frame-page.interface';
import { KcFrameLink } from '../kc-frame-link.interface';
import { KcFrameAction, KcFrameShell } from '../outside/kc-frame-contract';
import { KcOuterApp } from './kc-outer-app.interface';

const UNSEEN_SEARCH: NonNullable<KcFrameShell['search']> = { placeholder: '', value: '', hidden: true };
const UNSEEN_FILTER: NonNullable<KcFrameShell['filter']> = { label: '', value: '', hidden: true, options: [] };

@Component({
  selector: 'kc-outer-frame',
  imports: [KcAppFrameComponent, NgComponentOutlet, NgbTooltip],
  template: `<ng-template #switcher>
      <nav class="kc-outer-apps">
        @for (app of switchable(); track app.id) {
          <button type="button" class="kc-outer-app" [class]="app.style.stripeClass" [class.kc-outer-app-front]="app.id === front()"
            [attr.aria-current]="app.id === front() ? 'true' : null" [attr.aria-label]="app.title" [ngbTooltip]="app.title" container="body"
            (click)="appSelected.emit(app.id)">
            <span class="kc-outer-app-icon"><ng-container *ngComponentOutlet="app.style.icon" /></span>
          </button>
        }
      </nav>
    </ng-template>
    <kc-app-frame
      [steady]="true"
      [signedOut]="signedOut()"
      [role]="shell()?.role ?? frontApp()?.role ?? null"
      [logoLabel]="shell()?.title ?? frontApp()?.title ?? ''"
      [logoPath]="overview()"
      [pages]="pages()"
      [profilePath]="address(shell()?.profilePath ?? '/profile')"
      [settingsPath]="address(shell()?.settingsPath ?? '/settings')"
      [footerLinks]="footer()"
      [headerSlot]="switchable().length > 0 ? switcher : null"
      [showSearch]="!!head().search"
      [searchHidden]="quietHead() || signedOut() || (head().search?.hidden ?? false)"
      [searchPlaceholder]="head().search?.placeholder ?? ''"
      [searchValue]="search()"
      (searchValueChange)="typed($event)"
      (searchSubmitted)="action.emit({ type: 'search', value: $event, submit: true })"
      [showFilter]="!!head().filter"
      [filterHidden]="quietHead() || signedOut() || (head().filter?.hidden ?? false)"
      [filterLabel]="head().filter?.label ?? ''"
      [filterOptions]="head().filter?.options ?? []"
      [filterValue]="head().filter?.value ?? ''"
      (filterValueChange)="action.emit({ type: 'filter', value: $event })"
      [showNotifications]="!!head().bell"
      [notificationCount]="head().bell?.count ?? 0"
      [notificationProblem]="head().bell?.problem ?? false"
      (notificationsSelected)="action.emit({ type: 'bell' })"
      [signOutBusy]="shell()?.signOut?.busy ?? false"
      (signOutSelected)="action.emit({ type: 'signOut' })"
    >
      <ng-content />
    </kc-app-frame>`,
  styleUrl: './kc-outer-frame.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcOuterFrameComponent {
  readonly apps = input.required<readonly KcOuterApp[]>();
  readonly front = input.required<string>();
  readonly shell = input<KcFrameShell | null>(null);
  /** Links every footer starts with, the same for every app; of the app only its links to other sites (the source code) follow. */
  readonly legalLinks = input<readonly KcFrameLink[]>([]);
  /** True on a page that is not the app's working place (settings, profile, legal): search and filter keep their room, unseen. */
  readonly quietHead = input(false);
  readonly signedOut = input(false);
  /** The link to the source of the app in front, for the footer while the app shows none of its own (signed out, not loaded). */
  readonly sourceLink = input<KcFrameLink | null>(null);
  protected readonly frontApp = computed(() => this.apps().find((app) => app.id === this.front()));
  readonly appSelected = output<string>();

  /** What each app last showed in the head: a page of it that names no bell, or a quiet page no search, keeps it. */
  private readonly seen = new Map<string, Pick<KcFrameShell, 'search' | 'filter' | 'bell'>>();
  protected readonly head = computed<Pick<KcFrameShell, 'search' | 'filter' | 'bell'>>(() => {
    const shell = this.shell();
    const last = this.seen.get(this.front());
    if (this.signedOut()) {
      // The room stays, so the app symbols do not move; of an app never seen, room for both.
      return { search: last ? last.search : UNSEEN_SEARCH, filter: last ? last.filter : UNSEEN_FILTER, bell: null };
    }
    if (shell === null) return { search: null, filter: null, bell: null };
    const quiet = this.quietHead();
    const head = {
      search: shell.search ?? (quiet ? (last?.search ?? null) : null),
      filter: shell.filter ?? (quiet ? (last?.filter ?? null) : null),
      bell: shell.bell ?? last?.bell ?? null,
    };
    this.seen.set(this.front(), head);
    return head;
  });
  readonly action = output<KcFrameAction>();

  protected readonly switchable = computed(() => (this.apps().length < 2 ? [] : this.apps().map((app) => ({ ...app, style: kcBarRoleStyle(app.role) }))));
  protected readonly search = signal('');
  protected readonly pages = computed<readonly KcFramePage[]>(() =>
    (this.shell()?.pages ?? []).map(({ id, label, path, symbol }) => ({
      id,
      label,
      path: this.address(path ?? '/'),
      symbol,
      icon: symbol && Object.hasOwn(KC_NAV_SYMBOLS, symbol) ? KC_NAV_SYMBOLS[symbol] : KC_NAV_GENERAL_SYMBOL,
    })),
  );
  protected readonly overview = computed(() => {
    const start = this.shell()?.startPath;
    return start ? this.address(start) : (this.pages()[0]?.path ?? `/${this.front()}`);
  });
  protected readonly footer = computed<readonly KcFrameLink[]>(() => {
    const own = (this.shell()?.footer ?? []).flatMap(({ id, label, path, href }) => (path === undefined && href !== undefined ? [{ id, label, href }] : []));
    const source = this.sourceLink();
    return [...this.legalLinks(), ...(own.length > 0 || source === null ? own : [source])];
  });

  constructor() {
    effect(() => {
      const value = this.shell()?.search?.value ?? '';
      untracked(() => this.search.set(value));
    });
  }

  protected address(path: string): string {
    return `/${this.front()}${path}`;
  }

  protected typed(value: string): void {
    this.search.set(value);
    if (value !== (this.shell()?.search?.value ?? '')) this.action.emit({ type: 'search', value, submit: false });
  }
}
