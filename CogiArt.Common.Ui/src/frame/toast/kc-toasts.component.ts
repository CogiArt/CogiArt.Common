// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Draws the toasts of KcToastService at the top right, never over the head of the frame or the input bar: they start below the head;
 * where the bar stands low they end above it, where it was moved high they start below it. A message leaves after 3 seconds, a hint after 8, an alarm stays until it is
 * closed; the time waits while the pointer or the focus is on a toast. Message and hint are said as a status, an alarm as an
 * alert. A toast of an app that is not in front carries that app's symbol beside the symbol of its kind.
 */
import { NgComponentOutlet } from '@angular/common';
import { afterEveryRender, ChangeDetectionStrategy, Component, DOCUMENT, ElementRef, inject, input, signal } from '@angular/core';
import { NgbToast } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { kcBarRoleStyle } from '../../bar/kc-bar-role-style.helper';
import { KcBarRoleName } from '../../bar/kc-bar-role.type';
import { KcToastIconComponent } from './kc-toast-icon.component';
import { KC_TOAST_CLASSES, KC_TOAST_DELAY_MS, KC_TOAST_KIND_KEYS } from './kc-toast.constants';
import { KcToast } from './kc-toast.interface';
import { KcToastService } from './kc-toast.service';

const BAR = '.kc-bar-dock';
const HEAD = '.kc-frame-header';
const TOP = 75;
const GAP = 8;

@Component({
  selector: 'kc-toasts',
  imports: [NgbToast, NgComponentOutlet, TranslateModule, KcToastIconComponent],
  templateUrl: './kc-toasts.component.html',
  styleUrl: './kc-toasts.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcToastsComponent {
  private readonly service = inject(KcToastService);
  private readonly document = inject(DOCUMENT);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  /** The app in front, where a frame shows the toasts of several. */
  readonly front = input<KcBarRoleName | null>(null);

  protected readonly toasts = this.service.toasts;
  protected readonly classes = KC_TOAST_CLASSES;
  protected readonly delays = KC_TOAST_DELAY_MS;
  protected readonly held = signal(0);
  protected readonly kindKeys = KC_TOAST_KIND_KEYS;

  constructor() {
    afterEveryRender(() => this.keepClear());
  }

  protected symbol(toast: KcToast) {
    return toast.app === undefined || toast.app === this.front() ? null : kcBarRoleStyle(toast.app);
  }

  protected hold(id: number): void {
    this.held.set(id);
  }

  protected release(event: FocusEvent | MouseEvent): void {
    const toast = event.currentTarget as HTMLElement;
    if (event.relatedTarget instanceof Node && toast.contains(event.relatedTarget)) return;
    this.held.set(0);
  }

  protected remove(id: number): void {
    this.service.remove(id);
  }

  protected act(toast: KcToast): void {
    this.service.remove(toast.id);
    toast.action?.run();
  }

  private keepClear(): void {
    if (this.toasts().length === 0) return;
    const height = this.document.defaultView?.innerHeight ?? 0;
    const bar = this.shown(BAR);
    // On a narrow screen the head breaks into several lines, and the app switch stands in them.
    const head = this.shown(HEAD);
    const high = bar !== undefined && bar.top + bar.height / 2 < height / 2;
    const top = Math.max(TOP, head === undefined ? 0 : Math.round(head.bottom) + GAP, high ? Math.round(bar.bottom) + GAP : 0);
    const end = bar === undefined || high ? height : Math.round(bar.top);
    const style = this.host.nativeElement.style;
    style.top = `${top}px`;
    style.maxHeight = `${Math.max(0, end - top - GAP)}px`;
  }

  private shown(selector: string): DOMRect | undefined {
    return [...this.document.querySelectorAll(selector)]
      .filter((found) => !this.host.nativeElement.contains(found))
      .map((found) => found.getBoundingClientRect())
      .find((rect) => rect.height > 0);
  }
}
