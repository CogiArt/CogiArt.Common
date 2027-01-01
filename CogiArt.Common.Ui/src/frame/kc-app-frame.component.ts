// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The frame every app page sits in: the header (logo, search, the app's own header control, filter, information bell, sign out),
 * the icon rail (the pages of the app at the top, profile and settings at its foot), the main area for the app's content (usually
 * its router outlet; its id is KC_FRAME_MAIN_ID) and the footer. An icon of a page that declares an input "selected" gets true while
 * its page is open; the rail sets --iconStandartColor and --iconSelectedColor, so icons that paint themselves with these tokens
 * follow the colours of the rail. A page with a count shows it at its icon and says it in its name. A floating bar is not part of the frame: the app puts it beside the frame. Apart from the other apps in its head the frame holds no data, and it navigates only through the router links built from the paths the app passes in; the app
 * supplies every name, label, page, option and count.
 * With a house (contract 2, section 9) settings and profile have a plain head, the same in app and house: no search, bell,
 * filter, header control or footer links. An app that says sharedInHouse reports its pages (one without a symbol gets the general one) and its settings
 * sections, opens them when the shell asks, and leads its settings and profile to the house, whose pages
 * list the sections of the app in front themselves. A section on the app's profile path is reported with the user symbol.
 * With more than one app the logo carries the menu of all apps (kc-app-menu): a right click or the context key on the logo, or the
 * arrow beside it, opens it. A frame around several apps gives the entries (appMenu); in a plain browser with a full session of the
 * shared sign-in the frame asks the app's server for them itself, the app passes in nothing for it. The gear and the picture of an app that says sharedInHouse
 * lead to the house there too, once the server named it; until then, and without it, to the app's own pages.
 * While KC_SECTIONS_CONFIG.hasUnsavedInput of the app answers true, the window asks before it is closed or reloaded.
 * @param role - Role of the app; it gives the colour and the default logo icon. None (the house) keeps the frame neutral
 * @param logo - Component that replaces the role icon in the ring; null keeps the role icon
 * @param logoLabel - Accessible name of the logo, usually the app name; without it the logo is decoration
 * @param logoPath - Route of the app's start page; given, the logo is a link to it
 * @param showNotifications - False renders no information bell (default true)
 * @param showProfile - False renders no profile link in the rail (default true)
 * @param signOutBusy - True while signing out runs; the button is disabled meanwhile
 * @param pages - Pages of the app for the top of the rail, in display order
 * @param profilePath - Route of the profile page; default KC_SECTIONS_CONFIG.paths.profile, else /profile
 * @param settingsPath - Route of the settings page; default KC_SECTIONS_CONFIG.paths.settings, else /settings
 * @param footerLinks - Links of the footer, in display order
 * @param showSearch - False in an app or on a page that never has a search; pages that only sit between pages with one (profile,
 * settings) use searchHidden
 * @param searchPlaceholder - Placeholder and accessible name of the search field; empty uses "Search"
 * @param searchHidden - Keeps the search field in its place but invisible and out of reach, so that the head does not move
 * between pages with and without it (default false)
 * @param filterHidden - The same for the filter; it keeps its place also without options (default false)
 * @param searchValue - Text of the search field; two-way, so (searchValueChange) reports every input
 * @param showFilter - False where there is never a filter (profile and settings use filterHidden); without options no filter shows either
 * @param filterOptions - Choices of the filter pull-down
 * @param filterValue - Chosen value of the filter; two-way
 * @param filterLabel - Accessible name of the filter; empty uses "Filter"
 * @param notificationCount - Number on the bell; 0 shows none
 * @param notificationProblem - True only adds to the bell's spoken name that there is a problem; the bell looks the same, and the panel's entry says what it is
 * @param notificationIncomplete - True says in the bell's spoken name that the number does not cover everything
 * @param notificationPanel - Content of the panel under the bell; its implicit context value closes the panel. Without it the bell
 * only reports the click
 * @param notificationsOpen - Whether the panel is open; two-way. Escape and a click outside close it
 * @param headerSlot - Own control of the shown page in the header, for example a filter menu; null shows none
 * @param barSpace - True leaves room below the content, so a floating bar covers no page end; with a kc-bar-dock it is as high as the dock
 * @param profilePicture - Address of the profile picture, shown in the rail instead of the user icon; empty, or a picture that
 * cannot be loaded, shows the icon
 * @param searchMaxLength - Longest text of the search field; null does not limit it
 * @param plain - True gives the plain head on every page (the house)
 * @param appMenu - The apps a surrounding frame offers, for the menu at the logo; empty lets the frame ask for them itself
 * @param appChosen - An entry of appMenu was chosen, with its id
 * @param sharedInHouse - The app's settings and profile of the shared part are in the house; its own settings are then named in
 * settingsSections
 * @param settingsSections - The sections of the app's own settings, in their order
 * @param foreignPages - Pages of another app, shown as buttons that only give their id (the house)
 * @param foreignPageSelected - Click on one of them
 * @param backLink - Way back for a browser without the shell; null shows none
 * @param searchSubmitted - Enter or the search button, with the text
 * @param notificationsSelected - Click on the bell
 * @param signOutSelected - Click on sign out; asking first is up to the app
 */
import { DOCUMENT } from '@angular/common';
import { KC_FRAME_OUTSIDE } from './outside/kc-frame-outside.token';
import { KcFrameAction } from './outside/kc-frame-contract';
import { NgComponentOutlet, NgTemplateOutlet } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  effect,
  ElementRef,
  inject,
  input,
  model,
  output,
  reflectComponentType,
  signal,
  TemplateRef,
  Type,
  untracked,
  viewChild,
} from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive } from '@angular/router';
import { NgbTooltip } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { filter, map } from 'rxjs';
import { KcShellBridgeService } from '../core/shell/kc-shell-bridge.service';
import { KcSessionRestrictionService } from '../core/session/kc-session-restriction.service';
import { restrictedBannerKey } from '../core/session/restricted-text-keys.helper';
import { KC_SHELL_HOME, KcShellMessageType } from '../core/shell/kc-shell-message.constants';
import { KC_SHELL_NAV_SETTINGS_GROUP } from '../core/shell/kc-shell-nav.constants';
import { KC_APP_NAME, KC_NOTIFIER } from '../core/kc-tokens';
import { KcShellNavItem } from '../core/shell/kc-shell-nav-item.interface';
import { KcUnsavedInputService } from '../core/unsaved-input/kc-unsaved-input.service';
import { KC_SECTIONS_CONFIG } from './app-sections/kc-sections-config.token';
import { KcBarDockSpaceService } from '../bar/dock/kc-bar-dock-space.service';
import { kcBarRoleStyle } from '../bar/kc-bar-role-style.helper';
import { KcBarRoleName } from '../bar/kc-bar-role.type';
import { KcAppMenuChoice } from './app-switcher/kc-app-menu-choice.interface';
import { KcAppMenuComponent } from './app-switcher/kc-app-menu.component';
import { KcAppSwitcherItem } from './app-switcher/kc-app-switcher-item.interface';
import { kcAppSwitcherItems } from './app-switcher/kc-app-switcher-items.helper';
import { KcAppSwitcherService } from './app-switcher/kc-app-switcher.service';
import { KcIconFilterComponent } from './icons/kc-icon-filter.component';
import { KcIconNotificationComponent } from './icons/kc-icon-notification.component';
import { KcIconSettingComponent } from './icons/kc-icon-setting.component';
import { KcIconSignOutComponent } from './icons/kc-icon-sign-out.component';
import { KcIconUserComponent } from './icons/kc-icon-user.component';
import { KcHouseNavService } from './house/kc-house-nav.service';
import { KC_NAV_GENERAL_SYMBOL, KC_NAV_SYMBOLS } from './house/kc-nav-symbols.constants';
import { KcFrameBackLink } from './kc-frame-back-link.interface';
import { KcFrameSettingsSection } from './kc-frame-settings-section.interface';
import { KcFrameFilterOption } from './kc-frame-filter-option.interface';
import { KcFrameLink } from './kc-frame-link.interface';
import { KcFramePage } from './kc-frame-page.interface';
import { KC_FRAME_COUNT_REPORT_LIMIT } from './kc-frame-count.constants';
import { kcPageCount } from './kc-page-count.helper';
import { KcFrameShellItem } from './outside/kc-frame-shell-item.interface';
import {
  KC_FRAME_BADGE_LIMIT,
  KC_FRAME_FIXED_PAGE,
  KC_FRAME_MAIN_ID,
  KC_FRAME_NOTIFICATIONS_PANEL_ID,
} from './kc-frame.constants';

const ROOT_PATH = '/';
const ENTER_KEY = 'Enter';
const SELECTED_INPUT = 'selected';
const QUERY_OR_FRAGMENT = /[?#]/;
const HOUSE_FAILED_KEY = 'frame.house-failed';
const PAGE_COUNT_KEY = 'frame.page-count';
const PAGE_COUNT_ONE_KEY = 'frame.page-count-one';
const PAGE_COUNT_MORE_KEY = 'frame.page-count-more';
/** Name of the general symbol, KC_NAV_GENERAL_SYMBOL. */
const GENERAL_SYMBOL = 'notes';
const SECTION_SYMBOL = 'settings';
/** Names a section that lies on the app's profile, so the house lists it on its profile too. */
const PROFILE_SECTION_SYMBOL = 'user';

@Component({
  selector: 'kc-app-frame',
  imports: [
    NgbTooltip,
    NgComponentOutlet,
    NgTemplateOutlet,
    RouterLink,
    RouterLinkActive,
    TranslateModule,
    KcAppMenuComponent,
    KcIconFilterComponent,
    KcIconNotificationComponent,
    KcIconSettingComponent,
    KcIconSignOutComponent,
    KcIconUserComponent,
  ],
  templateUrl: './kc-app-frame.component.html',
  styleUrl: './kc-app-frame.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [KcAppSwitcherService],
  host: { '(document:click)': 'closeOnOutsideClick($event)', '(document:keydown.escape)': 'closeNotifications()' },
})
export class KcAppFrameComponent {
  readonly role = input<KcBarRoleName | null>(null);
  readonly logo = input<Type<unknown> | null>(null);
  readonly logoLabel = input('');
  readonly pages = input.required<readonly KcFramePage[]>();
  private readonly sections = inject(KC_SECTIONS_CONFIG);
  readonly profilePath = input<string>(this.sections.paths?.profile ?? KC_FRAME_FIXED_PAGE.PROFILE.path);
  readonly settingsPath = input<string>(this.sections.paths?.settings ?? KC_FRAME_FIXED_PAGE.SETTINGS.path);
  readonly footerLinks = input<readonly KcFrameLink[]>([]);
  readonly showSearch = input(true);
  readonly searchHidden = input(false);
  readonly searchPlaceholder = input('');
  readonly searchValue = model('');
  readonly showFilter = input(true);
  readonly filterHidden = input(false);
  readonly filterOptions = input<readonly KcFrameFilterOption[]>([]);
  readonly filterValue = model('');
  readonly filterLabel = input('');
  readonly notificationCount = input(0);
  readonly showNotifications = input(true);
  readonly showProfile = input(true);
  readonly signOutBusy = input(false);
  readonly logoPath = input('');

  readonly notificationPanel = input<TemplateRef<unknown> | null>(null);
  readonly headerSlot = input<TemplateRef<unknown> | null>(null);
  readonly notificationProblem = input(false);
  readonly notificationIncomplete = input(false);
  readonly notificationsOpen = model(false);
  readonly barSpace = input(false);
  readonly profilePicture = input('');
  readonly appMenu = input<readonly KcAppSwitcherItem[]>([]);
  readonly appChosen = output<string>();
  readonly searchMaxLength = input<number | null>(null);
  readonly searchSubmitted = output<string>();
  readonly notificationsSelected = output<void>();
  readonly signOutSelected = output<void>();

  readonly plain = input(false);
  /** True for a frame around several apps: it looks the same on every page, so no page makes it plain. */
  readonly steady = input(false);
  /** True while nobody is signed in: no sign-out button and no place of the navigation is marked. */
  readonly signedOut = input(false);
  readonly sharedInHouse = input(false);
  readonly settingsSections = input<readonly KcFrameSettingsSection[]>([]);
  readonly foreignPages = input<readonly KcShellNavItem[]>([]);
  readonly backLink = input<KcFrameBackLink | null>(null);
  readonly foreignPageSelected = output<string>();

  protected readonly restriction = inject(KcSessionRestrictionService);
  protected readonly restrictedKey = restrictedBannerKey;
  private readonly bridge = inject(KcShellBridgeService);
  private readonly barDockSpace = inject(KcBarDockSpaceService).height;
  private readonly main = viewChild<ElementRef<HTMLElement>>('main');
  private readonly houseNav = inject(KcHouseNavService);
  private readonly router = inject(Router);
  private readonly house = this.bridge.hasHouse();
  private readonly url = toSignal(
    this.router.events.pipe(
      filter((event) => event instanceof NavigationEnd),
      map((event) => event.urlAfterRedirects),
    ),
    { initialValue: this.router.url },
  );
  protected readonly inHouse = computed(() => this.house && this.sharedInHouse());
  private readonly path = computed(() => this.url().split(QUERY_OR_FRAGMENT)[0]);
  protected readonly plainHead = computed(
    () => !this.steady() && (this.plain() || (this.house && (this.path() === this.settingsPath() || this.path() === this.profilePath())) || this.atSettings()),
  );
  protected readonly appName = inject(KC_APP_NAME, { optional: true }) ?? '';
  private readonly document = inject(DOCUMENT);
  protected readonly switcher = inject(KcAppSwitcherService);
  protected readonly inSettings = computed(() => this.path() === this.settingsPath() || this.path().startsWith(this.settingsPath() + ROOT_PATH));
  /** With a house: a page of the app that holds settings of its own. The gear is the current point there. */
  protected readonly atSettings = computed(() => this.inHouse() && !this.plain() && this.settingsSections().some((section) => section.path === this.path()));
  protected readonly atProfile = computed(() => this.path() === this.profilePath());
  private readonly appMenuView = viewChild(KcAppMenuComponent);
  protected readonly apps = computed<readonly KcAppSwitcherItem[]>(() => {
    if (this.appMenu().length > 0) return this.appMenu();
    if (!this.switcher.offered()) return [];
    return kcAppSwitcherItems({ name: this.logoLabel() || this.appName, role: this.role() }, this.switcher.entries(), this.inSettings());
  });
  private readonly bellBox = viewChild<ElementRef<HTMLElement>>('bellBox');
  private readonly bell = viewChild<ElementRef<HTMLButtonElement>>('bell');
  protected readonly outside = inject(KC_FRAME_OUTSIDE, { optional: true });

  protected readonly mainId = KC_FRAME_MAIN_ID;
  protected readonly panelId = KC_FRAME_NOTIFICATIONS_PANEL_ID;
  protected readonly panelContext = { $implicit: (): void => this.closeNotifications() };
  protected readonly failedPicture = signal('');
  protected readonly picture = computed(() => (this.profilePicture() === this.failedPicture() ? '' : this.profilePicture()));
  protected readonly fixed = KC_FRAME_FIXED_PAGE;
  protected readonly rootPath = ROOT_PATH;
  protected readonly roleStyle = computed(() => {
    const role = this.role();
    return role === null ? null : kcBarRoleStyle(role);
  });
  protected readonly logoIcon = computed<Type<unknown> | null>(() => this.logo() ?? this.roleStyle()?.icon ?? null);
  protected readonly badge = computed(() => {
    const count = this.notificationCount();
    return count > KC_FRAME_BADGE_LIMIT ? `${KC_FRAME_BADGE_LIMIT}+` : String(count);
  });
  protected readonly badgeLimit = KC_FRAME_BADGE_LIMIT;
  /** As addresses, so that a page's path may carry a query. */
  protected readonly pageLinks = computed(() => new Map(this.pages().map(({ id, path }) => [id, this.router.parseUrl(path)])));
  private readonly reportedPages = computed<readonly KcFrameShellItem[]>(
    () =>
      this.pages().map(({ id, label, path, symbol, count }) => {
        const waiting = Math.min(kcPageCount(count), KC_FRAME_COUNT_REPORT_LIMIT);
        return { id, label, path, symbol: symbol || GENERAL_SYMBOL, ...(waiting > 0 ? { count: waiting } : {}) };
      }),
    { equal: (before, after) => JSON.stringify(before) === JSON.stringify(after) },
  );

  constructor() {
    this.followBarDock();
    this.joinHouse();
    this.joinOutside();
    const config = this.sections;
    if (config.hasUnsavedInput === undefined) return;
    const forget = inject(KcUnsavedInputService).watch(() => config.hasUnsavedInput?.() === true);
    inject(DestroyRef).onDestroy(forget);
  }

  protected openAppMenu(event: Event): void {
    const menu = this.appMenuView();
    if (menu === undefined) return;
    event.preventDefault();
    menu.open(event.currentTarget as HTMLElement);
  }

  protected chooseApp({ item, event }: KcAppMenuChoice): void {
    if (item.href) void this.switcher.open(event, item.href);
    else this.appChosen.emit(item.id);
  }

  protected countOf(page: KcFramePage): number {
    return this.signedOut() ? 0 : kcPageCount(page.count);
  }

  protected countText(count: number): string {
    return count > KC_FRAME_BADGE_LIMIT ? `${KC_FRAME_BADGE_LIMIT}+` : String(count);
  }

  protected countKey(count: number): string {
    if (count > KC_FRAME_BADGE_LIMIT) return PAGE_COUNT_MORE_KEY;
    return count === 1 ? PAGE_COUNT_ONE_KEY : PAGE_COUNT_KEY;
  }

  protected symbolOf(name: string): Type<unknown> {
    return Object.hasOwn(KC_NAV_SYMBOLS, name) ? KC_NAV_SYMBOLS[name] : KC_NAV_GENERAL_SYMBOL;
  }

  private openSection(id: string): boolean {
    const section = this.settingsSections().find((entry) => entry.id === id);
    if (section === undefined) return false;
    const target = section.fragment === undefined ? section.path : `${section.path}#${section.fragment}`;
    // The router ignores a navigation to the address it shows, so a second click on a section scrolls by itself.
    if (this.url() === target) this.document.getElementById(section.fragment ?? '')?.scrollIntoView();
    else void this.router.navigate([section.path], { fragment: section.fragment });
    return true;
  }

  /**
   * In a plain browser: the page of the shared part, for an app whose shared pages are in the house; null keeps the app's own page.
   * With a frame around the apps it is the frame's page of this app, which has the app's own part with it, else the house's.
   */
  protected houseHref(page: 'settings' | 'profile'): string | null {
    const origin = this.sharedInHouse() && !this.plain() ? this.switcher.houseOrigin() : null;
    if (origin === null) return null;
    const frame = this.switcher.frameOrigin();
    return frame === null || this.appName === '' ? `${origin}/${page}` : `${frame}/${this.appName.toLowerCase()}/${page}`;
  }

  protected openHouse(page: 'settings' | 'profile'): void {
    this.houseNav.openHouse(page);
  }

  /** The room the bar dock takes, as a custom property on the main area; the stylesheet uses it while barSpace is set. */
  private followBarDock(): void {
    effect(() => {
      const style = this.main()?.nativeElement.style;
      const height = this.barDockSpace();
      if (height === null) style?.removeProperty('--kcBarDockSpace');
      else style?.setProperty('--kcBarDockSpace', `${height}px`);
    });
  }

  /** With a frame outside the app: reports what that frame draws and takes what the person did there. */
  private joinOutside(): void {
    const outside = this.outside;
    if (outside === null) return;
    effect(() => {
      const shell = {
        role: this.role(),
        title: this.logoLabel() || this.appName,
        path: this.url(),
        startPath: this.logoPath(),
        pages: this.reportedPages(),
        profilePath: this.profilePath(),
        settingsPath: this.settingsPath(),
        footer: this.footerLinks(),
        search: this.showSearch() ? { placeholder: this.searchPlaceholder(), value: this.searchValue(), hidden: this.searchHidden() } : null,
        filter: this.showFilter() ? { label: this.filterLabel(), value: this.filterValue(), hidden: this.filterHidden(), options: this.filterOptions() } : null,
        bell: this.showNotifications() ? { count: this.notificationCount(), problem: this.notificationProblem() } : null,
        signOut: { busy: this.signOutBusy() },
        profilePicture: this.profilePicture(),
      };
      untracked(() => outside.report(shell));
    });
    const forget = outside.onAction((action) => this.actOn(action));
    inject(DestroyRef).onDestroy(() => {
      forget();
      outside.report(null);
    });
  }

  private actOn(action: KcFrameAction): void {
    if (action.type === 'search') {
      this.searchValue.set(action.value);
      if (action.submit) this.submitSearch();
    } else if (action.type === 'filter') {
      this.filterValue.set(action.value);
    } else if (action.type === 'bell') {
      this.selectNotifications();
    } else if (action.type === 'signOut') {
      this.signOutSelected.emit();
    }
  }

  private joinHouse(): void {
    if (!this.house) return;
    effect(() => this.houseNav.shared.set(this.inHouse()));
    effect(() => {
      if (this.inHouse() || this.plain()) untracked(() => this.bridge.start());
    });
    const notifier = inject(KC_NOTIFIER, { optional: true });
    const forget = this.bridge.onMessage((message) => {
      if (message.type === KcShellMessageType.OPEN_RESULT && message.role === KC_SHELL_HOME) notifier?.error(HOUSE_FAILED_KEY);
      if (message.type !== KcShellMessageType.NAV_OPEN || !this.inHouse() || this.openSection(message.id)) return;
      const page = this.pages().find((entry) => entry.id === message.id);
      if (page !== undefined) void this.router.navigateByUrl(page.path);
    });
    inject(DestroyRef).onDestroy(forget);
    effect(() => {
      if (!this.inHouse()) return;
      const pages = this.pages().map(({ id, label, symbol }) => ({ id, label, icon: symbol || GENERAL_SYMBOL }));
      const sections = this.settingsSections().map(({ id, label, symbol, path }) => ({
        id,
        label,
        icon: symbol || (path === this.profilePath() ? PROFILE_SECTION_SYMBOL : SECTION_SYMBOL),
        group: KC_SHELL_NAV_SETTINGS_GROUP,
      }) as const);
      const items = [...pages, ...sections];
      untracked(() => this.houseNav.report(items));
    });
  }

  protected iconInputs(icon: Type<unknown>, selected: boolean): Record<string, unknown> {
    const declared = reflectComponentType(icon)?.inputs.some((entry) => entry.templateName === SELECTED_INPUT) === true;
    return declared ? { [SELECTED_INPUT]: selected } : {};
  }

  protected selectNotifications(): void {
    if (this.notificationPanel()) this.notificationsOpen.update((open) => !open);
    this.notificationsSelected.emit();
  }

  protected closeNotifications(): void {
    if (!this.notificationsOpen()) return;
    if (this.bellBox()?.nativeElement.contains(document.activeElement)) this.bell()?.nativeElement.focus();
    this.notificationsOpen.set(false);
  }

  protected closeOnOutsideClick(event: Event): void {
    const box = this.bellBox()?.nativeElement;
    if (box && !event.composedPath().includes(box)) this.notificationsOpen.set(false);
  }

  protected submitOnEnter(event: KeyboardEvent): void {
    if (event.key !== ENTER_KEY || event.isComposing) return;
    this.submitSearch();
  }

  protected submitSearch(): void {
    this.searchSubmitted.emit(this.searchValue());
  }
}
