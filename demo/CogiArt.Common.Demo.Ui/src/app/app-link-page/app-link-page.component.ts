// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The app link page of the demo: the two real AppLink cards side by side with fake data, in the theme of the address, for the
 * screenshots. With code=1 it asks for a new code once, so the shown code appears.
 * @param params - The settings read from the address: theme, state of the linked card, code
 */
import { ChangeDetectionStrategy, Component, DestroyRef, effect, ElementRef, inject, input, OnInit } from '@angular/core';
import { DataAppLinkService, KcAppLinkClientsCardComponent, KcAppLinkSourceCardComponent } from '@cogiart/common/app-link';
import { ThemeService } from '@cogiart/common/theme';
import { APP_LINK_PAGE_CREATE_SELECTOR } from './app-link-page.constants';
import { fakeAppLinkData } from './app-link-page.fake';
import { AppLinkPageParams } from './app-link-page-params.interface';

@Component({
  selector: 'demo-app-link-page',
  imports: [KcAppLinkClientsCardComponent, KcAppLinkSourceCardComponent],
  providers: [{ provide: DataAppLinkService, useFactory: () => fakeAppLinkData(globalThis.location.search) }],
  templateUrl: './app-link-page.component.html',
  styleUrl: './app-link-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AppLinkPageComponent implements OnInit {
  readonly params = input.required<AppLinkPageParams>();

  private readonly theme = inject(ThemeService);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly destroyRef = inject(DestroyRef);

  constructor() {
    effect(() => this.theme.setTheme(this.params().theme));
  }

  ngOnInit(): void {
    if (!this.params().code) return;
    const timer = setTimeout(() => this.host.nativeElement.querySelector<HTMLButtonElement>(APP_LINK_PAGE_CREATE_SELECTOR)?.click());
    this.destroyRef.onDestroy(() => clearTimeout(timer));
  }
}
