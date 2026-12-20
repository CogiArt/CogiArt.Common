// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The folded form of the bar: a round button with the icon of the active role inside and a ring in the stripe colour of the role. It does no window logic and holds
 * no position; a press that moves no more than the drag threshold is a click (opened), a longer move is a drag the app or shell follows.
 * @param role - One of the three neutral roles (listen, write, conduct)
 * @param roleName - The app's own name, part of the accessible name of the button
 * @param opened - The button was clicked or activated with the keyboard (Enter or Space) and the press was not a drag
 * @param dragStarted - The press moved beyond the threshold; carries the position where the press began
 * @param dragMoved - The captured pointer moved while dragging
 * @param dragEnded - The drag ended (release, cancel, lost capture or no button pressed); cancelled tells which
 */
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { KC_BAR_CIRCLE_DRAG_THRESHOLD, KC_BAR_CIRCLE_PRIMARY_BUTTON } from './kc-bar-circle.constants';
import { KcBarPointer } from './kc-bar-pointer.interface';
import { KcBarRoleName } from './kc-bar-role.type';
import { kcBarRoleStyle } from './kc-bar-role-style.helper';

@Component({
  selector: 'kc-bar-circle',
  imports: [TranslateModule, FaIconComponent],
  templateUrl: './kc-bar-circle.component.html',
  styleUrl: './kc-bar-circle.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcBarCircleComponent {
  readonly role = input.required<KcBarRoleName>();
  readonly roleName = input.required<string>();

  readonly opened = output<void>();
  readonly dragStarted = output<KcBarPointer>();
  readonly dragMoved = output<KcBarPointer>();
  readonly dragEnded = output<KcBarPointer>();

  protected readonly roleStyle = computed(() => kcBarRoleStyle(this.role()));

  private activePointerId: number | null = null;
  private origin: KcBarPointer | null = null;
  private dragging = false;
  private suppressClick = false;

  protected onPointerDown(event: PointerEvent): void {
    if (event.button !== KC_BAR_CIRCLE_PRIMARY_BUTTON || this.activePointerId !== null) {
      return;
    }
    this.activePointerId = event.pointerId;
    this.origin = this.pointerOf(event, false);
    this.dragging = false;
    this.suppressClick = false;
    try {
      (event.currentTarget as HTMLElement).setPointerCapture(event.pointerId);
    } catch {
      return;
    }
  }

  protected onPointerMove(event: PointerEvent): void {
    if (event.pointerId !== this.activePointerId || this.origin === null) {
      return;
    }
    if (event.buttons === 0) {
      this.onPointerEnd(event, false);
      return;
    }
    if (!this.dragging) {
      const distance = Math.hypot(event.clientX - this.origin.clientX, event.clientY - this.origin.clientY);
      if (distance <= KC_BAR_CIRCLE_DRAG_THRESHOLD) {
        return;
      }
      this.dragging = true;
      this.dragStarted.emit(this.origin);
    }
    this.dragMoved.emit(this.pointerOf(event, false));
  }

  protected onPointerEnd(event: PointerEvent, cancelled: boolean): void {
    if (event.pointerId !== this.activePointerId) {
      return;
    }
    this.activePointerId = null;
    this.origin = null;
    if (this.dragging) {
      this.dragging = false;
      this.suppressClick = !cancelled;
      this.dragEnded.emit(this.pointerOf(event, cancelled));
    }
  }

  protected onClick(): void {
    if (this.suppressClick) {
      this.suppressClick = false;
      return;
    }
    this.opened.emit();
  }

  private pointerOf(event: PointerEvent, cancelled: boolean): KcBarPointer {
    return { pointerId: event.pointerId, clientX: event.clientX, clientY: event.clientY, cancelled };
  }
}
