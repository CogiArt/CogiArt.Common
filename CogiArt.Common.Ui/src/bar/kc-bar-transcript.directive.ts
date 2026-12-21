// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Marks the element an app projects into the transcript overlay slot of kc-bar. It keeps the id the app gave the element and
 * generates a unique one when there is none, so the conversation toggle can point to it with aria-controls.
 */
import { Directive, ElementRef, inject } from '@angular/core';
import { KC_BAR_TRANSCRIPT_ID_PREFIX } from './kc-bar.constants';

let nextTranscriptId = 0;

@Directive({ selector: '[kcBarTranscript]' })
export class KcBarTranscriptDirective {
  private readonly element = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;

  constructor() {
    if (this.element.id === '') {
      this.element.id = KC_BAR_TRANSCRIPT_ID_PREFIX + nextTranscriptId++;
    }
  }

  get elementId(): string {
    return this.element.id;
  }
}