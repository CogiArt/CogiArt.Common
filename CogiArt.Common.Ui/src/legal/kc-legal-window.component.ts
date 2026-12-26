// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The window of the legal pages over the whole app: the backdrop with the app's photo, a card with the text, and three ways to
 * close it (the cross, the button and Escape; a click beside the card does nothing). Escape pressed inside is not passed on.
 * The focus moves in when the window opens and back to where it was when it goes. The app puts the page into it.
 * @param pageKey - Names the page shown; another one starts at its top
 * @param labelledBy - Id of the heading that names the window
 * @param label - Name of the window while that heading is not there
 * @param covered - Whether another window lies above, which then takes Escape
 * @param closed - The person asked to close the window
 */
import { ChangeDetectionStrategy, Component, DestroyRef, DOCUMENT, effect, ElementRef, inject, input, output, viewChild } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';

@Component({
  selector: 'kc-legal-window',
  imports: [TranslateModule],
  templateUrl: './kc-legal-window.component.html',
  styleUrl: './kc-legal-window.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(document:keydown.escape)': 'closeOnEscape($event)' },
})
export class KcLegalWindowComponent {
  readonly pageKey = input('');
  readonly labelledBy = input('kc-legal-title');
  readonly label = input('');
  readonly covered = input(false);
  readonly closed = output<void>();

  private readonly body = viewChild.required<ElementRef<HTMLElement>>('body');
  private readonly cross = viewChild.required<ElementRef<HTMLButtonElement>>('cross');
  private readonly document = inject(DOCUMENT);

  constructor() {
    const before = this.document.activeElement as HTMLElement | null;
    let focused = false;
    effect(() => {
      this.pageKey();
      this.body().nativeElement.scrollTop = 0;
      if (!focused) this.cross().nativeElement.focus();
      focused = true;
    });

    inject(DestroyRef).onDestroy(() => {
      queueMicrotask(() => {
        if (before?.isConnected) before.focus();
      });
    });
  }

  /** Bound on the window itself, which keeps the key from everything around it, and on the document for a focus that left it. */
  protected closeOnEscape(event: Event): void {
    if (this.covered()) return;
    event.preventDefault();
    event.stopPropagation();
    this.closed.emit();
  }
}
