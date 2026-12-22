// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The frame page of the demo: the real kc-app-frame with neutral sample pages, filter, count, footer links and content, in the
 * theme and role of the address. Search and filter are hidden on profile and settings, as an app would do. It is the page the
 * screenshot script (npm run frame-gallery) photographs.
 * @param params - The settings read from the address: theme (light or dark) and role
 */
import { ChangeDetectionStrategy, Component, computed, effect, inject, input } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router } from '@angular/router';
import { filter, map } from 'rxjs';
import { KC_FRAME_FIXED_PAGE, KcAppFrameComponent } from '@cogiart/common/frame';
import { ThemeService } from '@cogiart/common/theme';
import { FramePageParams } from './frame-page-params.interface';
import { FRAME_PAGE_CARDS, FRAME_PAGE_LINKS, FRAME_PAGE_NOTIFICATION_COUNT, FRAME_PAGE_SAMPLES } from './frame-page.constants';

const PAGES_WITHOUT_SEARCH: readonly string[] = [KC_FRAME_FIXED_PAGE.PROFILE.path, KC_FRAME_FIXED_PAGE.SETTINGS.path];
const QUERY_START = '?';

@Component({
  selector: 'demo-frame-page',
  imports: [KcAppFrameComponent],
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
  protected readonly cards = FRAME_PAGE_CARDS;
  protected readonly count = FRAME_PAGE_NOTIFICATION_COUNT;
  protected readonly searchable = computed(() => !PAGES_WITHOUT_SEARCH.includes(this.url().split(QUERY_START)[0]));

  constructor() {
    effect(() => this.theme.setTheme(this.params().theme));
  }
}
