// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The bar gallery page of the demo: the real kc-bar in its three roles (listen, write, conduct) stacked under each other, with dummy text, in the theme of the address. With the hint the speech
 * stand-in is unreachable, so each microphone is locked and its hint popover is opened through the bar's own hover mechanism (a mouseenter on the microphone wrap). It is the page the screenshot
 * gate (npm run bar-gallery) photographs; a bar is not reported done before its pictures were looked at.
 * @param params - The settings read from the address: theme (light or dark) and whether the microphone hint state is shown
 */
import { afterNextRender, ChangeDetectionStrategy, Component, computed, effect, ElementRef, inject, input } from '@angular/core';
import { KcBarComponent, KcBarFieldDirective } from '@cogiart/common/bar';
import { ThemeService } from '@cogiart/common/theme';
import { BAR_GALLERY_ENTRIES, BAR_GALLERY_PAGE_ID } from './bar-gallery.constants';
import { BarGalleryParams } from './bar-gallery-params.interface';
import { createBarGallerySpeech } from './bar-gallery-speech.fake';

const MICROPHONE_WRAP = '.kc-bar-microphone-wrap';

@Component({
  selector: 'demo-bar-gallery',
  imports: [KcBarComponent, KcBarFieldDirective],
  templateUrl: './bar-gallery.component.html',
  styleUrl: './bar-gallery.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BarGalleryComponent {
  readonly params = input.required<BarGalleryParams>();
  protected readonly entries = BAR_GALLERY_ENTRIES;
  protected readonly pageId = BAR_GALLERY_PAGE_ID;
  protected readonly speech = computed(() => createBarGallerySpeech(this.params().hint));

  private readonly theme = inject(ThemeService);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;

  constructor() {
    effect(() => this.theme.setTheme(this.params().theme));
    afterNextRender(() => {
      if (!this.params().hint) return;
      for (const wrap of Array.from(this.host.querySelectorAll(MICROPHONE_WRAP))) wrap.dispatchEvent(new MouseEvent('mouseenter'));
    });
  }
}
