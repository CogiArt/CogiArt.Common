// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The bar gallery page of the demo: the real kc-bar in its three roles (listen, write, conduct) stacked under each other, with every button, dummy text, the field of the multiline bar focused, one switchable role icon and the reset of
 * border and background an app gives its field, in the theme of the address. The narrow variant limits the page to a phone width. With the hint the speech
 * stand-in is unreachable, so each microphone is locked and its hint popover is opened by a press on it; the press does not travel on, since a press elsewhere would close the hint of the other bars. It is the page the screenshot
 * gate (npm run bar-gallery) photographs; a bar is not reported done before its pictures were looked at.
 * @param params - The settings read from the address: theme (light or dark), whether the microphone hint state is shown and whether the page is narrow
 */
import { afterNextRender, ChangeDetectionStrategy, Component, computed, effect, ElementRef, inject, input } from '@angular/core';
import { KcBarComponent, KcBarFieldDirective, KcPanelFrameComponent } from '@cogiart/common/bar';
import { ThemeService } from '@cogiart/common/theme';
import { BAR_GALLERY_ENTRIES, BAR_GALLERY_PAGE_ID, BAR_GALLERY_PANEL_ANSWERS, BAR_GALLERY_PANEL_QUESTION } from './bar-gallery.constants';
import { BarGalleryParams } from './bar-gallery-params.interface';
import { createBarGallerySpeech } from './bar-gallery-speech.fake';

const MICROPHONE = '.kc-bar-microphone';
const MULTILINE_FIELD = '.kc-bar-row-multiline textarea';

@Component({
  selector: 'demo-bar-gallery',
  imports: [KcBarComponent, KcBarFieldDirective, KcPanelFrameComponent],
  templateUrl: './bar-gallery.component.html',
  styleUrl: './bar-gallery.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BarGalleryComponent {
  readonly params = input.required<BarGalleryParams>();
  protected readonly entries = BAR_GALLERY_ENTRIES;
  protected readonly pageId = BAR_GALLERY_PAGE_ID;
  protected readonly question = BAR_GALLERY_PANEL_QUESTION;
  protected readonly answers = BAR_GALLERY_PANEL_ANSWERS;
  protected readonly speech = computed(() => createBarGallerySpeech(this.params().hint));

  private readonly theme = inject(ThemeService);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;

  constructor() {
    effect(() => this.theme.setTheme(this.params().theme));
    afterNextRender(() => {
      this.host.querySelector<HTMLTextAreaElement>(MULTILINE_FIELD)?.focus();
      if (!this.params().hint) return;
      for (const microphone of Array.from(this.host.querySelectorAll<HTMLButtonElement>(MICROPHONE))) microphone.dispatchEvent(new MouseEvent('click', { bubbles: false }));
    });
  }
}
