// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The app link page of the demo: the two real AppLink cards side by side with fake data, in the theme of the address, for the
 * screenshots. With code=1 it asks for a new code once, so the shown code appears; with role=... the cards sit inside the app frame
 * of that role, so their filled buttons take the role colour.
 * @param params - The settings read from the address: theme, state of the linked card, code, role
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, effect, ElementRef, inject, input, OnInit } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { DataAppLinkService, KcAppLinkClientsCardComponent, KcAppLinkSourceCardComponent } from '@cogiart/common/app-link';
import { KcAppFrameComponent } from '@cogiart/common/frame';
import { ThemeService } from '@cogiart/common/theme';
import { FRAME_PAGE_SAMPLES } from '../frame-page/frame-page.constants';
import { APP_LINK_PAGE_CREATE_SELECTOR } from './app-link-page.constants';
import { fakeAppLinkData } from './app-link-page.fake';
import { AppLinkPageParams } from './app-link-page-params.interface';

@Component({
  selector: 'demo-app-link-page',
  imports: [NgTemplateOutlet, KcAppFrameComponent, KcAppLinkClientsCardComponent, KcAppLinkSourceCardComponent],
  providers: [{ provide: DataAppLinkService, useFactory: () => fakeAppLinkData(globalThis.location.search) }],
  templateUrl: './app-link-page.component.html',
  styleUrl: './app-link-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AppLinkPageComponent implements OnInit {
  readonly params = input.required<AppLinkPageParams>();

  protected readonly pages = computed(() => {
    const role = this.params().role;
    return role === null ? [] : FRAME_PAGE_SAMPLES[role].pages;
  });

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
