// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The frame page of the demo: the real kc-app-frame with neutral sample pages, filter, count, footer links and content, in the
 * theme and role of the address. Search and filter are hidden on profile and settings, as an app would do. It is the page the
 * screenshot script (npm run frame-gallery) photographs.
 * @param params - The settings read from the address: theme (light, dark or warm), role, and whether the own header parts of the frame
 * (bell panel, header control, picture, room for a bar) show, the panel is open and the bell reports a problem
 */
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, linkedSignal, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router } from '@angular/router';
import { filter, map } from 'rxjs';
import { KC_BAR_ROLE_STYLES } from '@cogiart/common/bar';
import { KcIconCommandDirective } from '@cogiart/common/core';
import {
  KC_FRAME_FIXED_PAGE,
  KcAppFrameComponent,
  KcIconNotesComponent,
  KcIconRefreshComponent,
  KcNoteCardComponent,
  KcPageTitleComponent,
  KcSectionHeaderComponent,
  KcSettingsCardComponent,
} from '@cogiart/common/frame';
import { ThemeService } from '@cogiart/common/theme';
import { FramePageParams } from './frame-page-params.interface';
import {
  FRAME_PAGE_LINKS,
  FRAME_PAGE_NOTES,
  FRAME_PAGE_NOTIFICATION_COUNT,
  FRAME_PAGE_PAGE_TITLES,
  FRAME_PAGE_PANEL_LINES,
  FRAME_PAGE_PICTURE,
  FRAME_PAGE_SAMPLES,
  FRAME_PAGE_SECTIONS,
} from './frame-page.constants';

const PAGES_WITHOUT_SEARCH: readonly string[] = [KC_FRAME_FIXED_PAGE.PROFILE.path, KC_FRAME_FIXED_PAGE.SETTINGS.path];
const QUERY_START = '?';

@Component({
  selector: 'demo-frame-page',
  imports: [
    KcAppFrameComponent,
    KcIconCommandDirective,
    KcIconNotesComponent,
    KcIconRefreshComponent,
    KcNoteCardComponent,
    KcPageTitleComponent,
    KcSectionHeaderComponent,
    KcSettingsCardComponent,
  ],
  templateUrl: './frame-page.component.html',
  styleUrl: './frame-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FramePageComponent {
  readonly params = input.required<FramePageParams>();

  private readonly router = inject(Router);
  private readonly theme = inject(ThemeService);
  private readonly url = toSignal(
    this.router.events.pipe(
      filter((event) => event instanceof NavigationEnd),
      map((event) => event.urlAfterRedirects),
    ),
    { initialValue: this.router.url },
  );

  protected readonly sample = computed(() => FRAME_PAGE_SAMPLES[this.params().role]);
  protected readonly links = FRAME_PAGE_LINKS;
  protected readonly notes = FRAME_PAGE_NOTES;
  protected readonly sections = FRAME_PAGE_SECTIONS;
  protected readonly sharedOpen = signal(true);
  protected readonly ownOpen = signal(true);
  protected readonly count = FRAME_PAGE_NOTIFICATION_COUNT;
  protected readonly picture = FRAME_PAGE_PICTURE;
  protected readonly panelLines = FRAME_PAGE_PANEL_LINES;
  protected readonly panelOpen = linkedSignal(() => this.params().panelOpen);
  protected readonly roleIcon = computed(() => KC_BAR_ROLE_STYLES[this.params().role].icon);
  private readonly path = computed(() => this.url().split(QUERY_START)[0]);
  protected readonly searchable = computed(() => !PAGES_WITHOUT_SEARCH.includes(this.path()));
  protected readonly settingsLike = computed(() => !this.searchable());
  protected readonly title = computed(
    () => FRAME_PAGE_PAGE_TITLES[this.path()] ?? this.sample().pages.find((page) => page.path === this.path())?.label ?? this.sample().pages[0].label,
  );

  constructor() {
    effect(() => this.theme.setTheme(this.params().theme));
  }
}
