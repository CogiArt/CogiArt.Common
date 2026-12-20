// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The frame of the shared input bar: role stripe and role icon, grip, fold, the slots the app fills, the app's own field in the
 * default slot and the conversation toggle. It never writes the text of the app's field, moves nothing itself and calls no server;
 * every decision is an output the app handles. The row is exposed through rowElement so the app can measure and place it.
 * @param role - One of the three neutral roles (listen, write, conduct)
 * @param roleName - The app's own text for the role: tooltip of the role icon and part of the row's accessible name
 * @param canFold - False disables the fold command
 * @param conversationShown - Whether the conversation is shown (aria-pressed of the toggle)
 * @param escapeScope - bar: Escape counts only when it comes from inside the bar; document: from anywhere on the page
 * @param foldRequested - The fold command was used
 * @param moveStarted - A press on the grip began (primary mouse button, or any primary pointer)
 * @param movedBy - An arrow key on the grip asks to move by a fixed step
 * @param moveReset - Home or a double click on the grip asks for the default position
 * @param pointerMoved - The captured pointer moved while dragging the grip
 * @param pointerEnded - The drag ended (release, cancel, lost capture or no button pressed); cancelled tells which
 * @param conversationToggled - The conversation toggle was used
 * @param escaped - Escape was pressed within the escape scope
 */
import { ChangeDetectionStrategy, Component, computed, ElementRef, inject, input, output, viewChild } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { COMMAND_ICONS, KcIconCommandDirective } from '../core';
import { KcBarEscapeScopeName } from './kc-bar-escape-scope.type';
import { KcBarMove } from './kc-bar-move.interface';
import { KcBarPointer } from './kc-bar-pointer.interface';
import { KC_BAR_ROLE_STYLES } from './kc-bar-role.constants';
import { KcBarRoleName } from './kc-bar-role.type';
import {
  KC_BAR_ESCAPE_KEY,
  KC_BAR_GRIP_HINT_ID_PREFIX,
  KC_BAR_GRIP_STEP,
  KC_BAR_PRIMARY_BUTTON,
  KcBarEscapeScope,
  KcBarGripKey,
} from './kc-bar.constants';

let nextGripHintId = 0;

@Component({
  selector: 'kc-bar',
  imports: [TranslateModule, FaIconComponent, KcIconCommandDirective],
  templateUrl: './kc-bar.component.html',
  styleUrl: './kc-bar.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(document:keydown)': 'onDocumentKeyDown($event)' },
})
export class KcBarComponent {
  readonly role = input.required<KcBarRoleName>();
  readonly roleName = input.required<string>();
  readonly canFold = input(true);
  readonly conversationShown = input(false);
  readonly escapeScope = input<KcBarEscapeScopeName>(KcBarEscapeScope.BAR);

  readonly foldRequested = output<void>();
  readonly moveStarted = output<void>();
  readonly movedBy = output<KcBarMove>();
  readonly moveReset = output<void>();
  readonly pointerMoved = output<KcBarPointer>();
  readonly pointerEnded = output<KcBarPointer>();
  readonly conversationToggled = output<void>();
  readonly escaped = output<void>();

  private readonly rowRef = viewChild.required<ElementRef<HTMLElement>>('row');
  private readonly gripRef = viewChild.required<ElementRef<HTMLElement>>('grip');
  readonly rowElement = computed(() => this.rowRef().nativeElement);

  protected readonly icons = COMMAND_ICONS;
  protected readonly gripHintId = KC_BAR_GRIP_HINT_ID_PREFIX + nextGripHintId++;
  protected readonly roleStyle = computed(() => {
    const style = (KC_BAR_ROLE_STYLES as Record<string, (typeof KC_BAR_ROLE_STYLES)[KcBarRoleName] | undefined>)[this.role()];
    if (style === undefined) {
      throw new Error(`Unknown bar role "${this.role()}"; expected one of: ${Object.keys(KC_BAR_ROLE_STYLES).join(', ')}`);
    }
    return style;
  });

  private activePointerId: number | null = null;
  private pointerEventsSeen = false;
  private captureFailed = false;
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;

  protected onGripMouseDown(event: MouseEvent): void {
    if (!this.pointerEventsSeen && event.button === KC_BAR_PRIMARY_BUTTON) {
      this.moveStarted.emit();
    }
  }

  protected onGripPointerDown(event: PointerEvent): void {
    this.pointerEventsSeen = true;
    if (event.button !== KC_BAR_PRIMARY_BUTTON) {
      return;
    }
    this.activePointerId = event.pointerId;
    try {
      this.gripRef().nativeElement.setPointerCapture(event.pointerId);
    } catch {
      this.captureFailed = true;
    }
    this.moveStarted.emit();
  }

  protected onGripPointerMove(event: PointerEvent): void {
    if (event.pointerId !== this.activePointerId) {
      return;
    }
    if (event.buttons === 0) {
      this.onGripPointerEnd(event, false);
      return;
    }
    this.pointerMoved.emit(this.pointerOf(event, false));
  }

  protected onGripPointerEnd(event: PointerEvent, cancelled: boolean): void {
    if (event.pointerId !== this.activePointerId) {
      return;
    }
    this.activePointerId = null;
    this.pointerEnded.emit(this.pointerOf(event, cancelled));
  }

  protected onGripKeyDown(event: KeyboardEvent): void {
    const move = this.moveOf(event.key);
    if (move !== null) {
      event.preventDefault();
      this.movedBy.emit(move);
    } else if (event.key === KcBarGripKey.HOME) {
      event.preventDefault();
      this.moveReset.emit();
    }
  }

  protected onDocumentKeyDown(event: KeyboardEvent): void {
    if (event.key !== KC_BAR_ESCAPE_KEY) {
      return;
    }
    const inside = event.target instanceof Node && this.host.contains(event.target);
    if (this.escapeScope() === KcBarEscapeScope.DOCUMENT || inside) {
      this.escaped.emit();
    }
  }

  private pointerOf(event: PointerEvent, cancelled: boolean): KcBarPointer {
    return { pointerId: event.pointerId, clientX: event.clientX, clientY: event.clientY, cancelled };
  }

  private moveOf(key: string): KcBarMove | null {
    switch (key) {
      case KcBarGripKey.LEFT:
        return { dx: -KC_BAR_GRIP_STEP, dy: 0 };
      case KcBarGripKey.RIGHT:
        return { dx: KC_BAR_GRIP_STEP, dy: 0 };
      case KcBarGripKey.UP:
        return { dx: 0, dy: -KC_BAR_GRIP_STEP };
      case KcBarGripKey.DOWN:
        return { dx: 0, dy: KC_BAR_GRIP_STEP };
      default:
        return null;
    }
  }
}
