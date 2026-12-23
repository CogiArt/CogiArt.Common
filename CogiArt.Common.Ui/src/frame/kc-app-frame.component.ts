// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The frame every app page sits in: the header (logo, search, filter, information bell, sign out), the icon rail (the pages of
 * the app at the top, profile and settings at its foot), the main area for the app's content (usually its router outlet) and the
 * footer. The frame holds no data and navigates only through the router links built from the paths the app passes in; the app
 * supplies every name, label, page, option and count.
 * @param role - Role of the app; it gives the colour and the default logo icon
 * @param logo - Component that replaces the role icon in the ring; null keeps the role icon
 * @param logoLabel - Accessible name of the logo, usually the app name; without it the logo is decoration
 * @param logoPath - Route of the app's start page; given, the logo is a link to it
 * @param showNotifications - False renders no information bell (default true)
 * @param showProfile - False renders no profile link in the rail (default true)
 * @param signOutBusy - True while signing out runs; the button is disabled meanwhile
 * @param pages - Pages of the app for the top of the rail, in display order
 * @param profilePath - Route of the profile page
 * @param settingsPath - Route of the settings page
 * @param footerLinks - Links of the footer, in display order
 * @param showSearch - False on pages without a search (profile, settings)
 * @param searchPlaceholder - Placeholder and accessible name of the search field; empty uses "Search"
 * @param searchValue - Text of the search field; two-way
 * @param showFilter - False on pages without a filter; without options no filter shows either
 * @param filterOptions - Choices of the filter pull-down
 * @param filterValue - Chosen value of the filter; two-way
 * @param filterLabel - Accessible name of the filter; empty uses "Filter"
 * @param notificationCount - Number on the bell; 0 shows none
 * @param searchSubmitted - Enter or the search button, with the text
 * @param notificationsSelected - Click on the bell
 * @param signOutSelected - Click on sign out; asking first is up to the app
 */
import { NgComponentOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input, model, output, Type } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { kcBarRoleStyle } from '../bar/kc-bar-role-style.helper';
import { KcBarRoleName } from '../bar/kc-bar-role.type';
import { KcIconFilterComponent } from './icons/kc-icon-filter.component';
import { KcIconNotificationComponent } from './icons/kc-icon-notification.component';
import { KcIconSettingComponent } from './icons/kc-icon-setting.component';
import { KcIconSignOutComponent } from './icons/kc-icon-sign-out.component';
import { KcIconUserComponent } from './icons/kc-icon-user.component';
import { KcFrameFilterOption } from './kc-frame-filter-option.interface';
import { KcFrameLink } from './kc-frame-link.interface';
import { KcFramePage } from './kc-frame-page.interface';
import { KC_FRAME_BADGE_LIMIT, KC_FRAME_FIXED_PAGE } from './kc-frame.constants';

const ROOT_PATH = '/';
const ENTER_KEY = 'Enter';

@Component({
  selector: 'kc-app-frame',
  imports: [
    NgComponentOutlet,
    RouterLink,
    RouterLinkActive,
    TranslateModule,
    KcIconFilterComponent,
    KcIconNotificationComponent,
    KcIconSettingComponent,
    KcIconSignOutComponent,
    KcIconUserComponent,
  ],
  templateUrl: './kc-app-frame.component.html',
  styleUrl: './kc-app-frame.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcAppFrameComponent {
  readonly role = input.required<KcBarRoleName>();
  readonly logo = input<Type<unknown> | null>(null);
  readonly logoLabel = input('');
  readonly pages = input.required<readonly KcFramePage[]>();
  readonly profilePath = input<string>(KC_FRAME_FIXED_PAGE.PROFILE.path);
  readonly settingsPath = input<string>(KC_FRAME_FIXED_PAGE.SETTINGS.path);
  readonly footerLinks = input<readonly KcFrameLink[]>([]);
  readonly showSearch = input(true);
  readonly searchPlaceholder = input('');
  readonly searchValue = model('');
  readonly showFilter = input(true);
  readonly filterOptions = input<readonly KcFrameFilterOption[]>([]);
  readonly filterValue = model('');
  readonly filterLabel = input('');
  readonly notificationCount = input(0);
  readonly showNotifications = input(true);
  readonly showProfile = input(true);
  readonly signOutBusy = input(false);
  readonly logoPath = input('');

  readonly searchSubmitted = output<string>();
  readonly notificationsSelected = output<void>();
  readonly signOutSelected = output<void>();

  protected readonly fixed = KC_FRAME_FIXED_PAGE;
  protected readonly rootPath = ROOT_PATH;
  protected readonly roleStyle = computed(() => kcBarRoleStyle(this.role()));
  protected readonly logoIcon = computed<Type<unknown>>(() => this.logo() ?? this.roleStyle().icon);
  protected readonly badge = computed(() => {
    const count = this.notificationCount();
    return count > KC_FRAME_BADGE_LIMIT ? `${KC_FRAME_BADGE_LIMIT}+` : String(count);
  });

  protected submitOnEnter(event: KeyboardEvent): void {
    if (event.key !== ENTER_KEY || event.isComposing) return;
    this.submitSearch();
  }

  protected submitSearch(): void {
    this.searchSubmitted.emit(this.searchValue());
  }
}
