// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The dock of the shared input bar: it floats at the bottom of the main area above the footer and can be moved, folded to a round
 * button and remembers both, per app, on this device. What it shows comes from the app as templates (kcBarDockContent, kcBarDockAbove,
 * kcBarDockOverlay). A kc-bar anywhere inside the dock, also in the view of a composer of the app, connects itself: its grip moves the
 * dock (drag, arrow keys; Home and double click reset) and its fold command folds it, so the app wires nothing and only sets showGrip,
 * showFold and canFold on the bar. The row of that bar always stays inside the main content area (KC_FRAME_MAIN_ID; the window where
 * there is none) and is clamped again when the window changes and when the dock changes its size (a growing text): near the top it
 * moves down as far as needed and returns to the chosen place when it shrinks again. The dock reports its height
 * (KcBarDockSpaceService), so the app frame leaves as much room below the page content (barSpace).
 * Folded, the round button keeps to the bottom end of the main area (the chosen place is kept for the next unfolding). The content
 * stays alive and is only hidden, so a text in it is kept. Unfolding with the button puts the focus into the field of the bar; expand()
 * of the app does not move the focus.
 * Where it is never shown: in a window of the desktop client (the client marker, KcShellHostService) and on the pages the client shows
 * in windows of its own (/bar, /panel). There the dock draws nothing and creates none of the templates, so no second bar, microphone or
 * listener exists; the app reads shown() where it needs to know.
 * @param role - The role of the bar, for the ring and the icon of the round button
 * @param roleName - The app's own name of the role, part of the accessible name of the round button
 * @param overDialog - True lifts the dock above an open dialog (default false)
 * @param folded - The dock was folded
 * @param unfolded - The dock was unfolded, by the owner or by expand()
 * @param shown - Whether the dock is shown in this window and on this page
 * @param collapsed - Whether the dock is folded
 * @param overlaySide - The side of the row with more room, where the overlay stands
 */
import { Location, NgComponentOutlet, NgTemplateOutlet } from '@angular/common';
import {
  afterNextRender,
  ChangeDetectionStrategy,
  Component,
  computed,
  contentChild,
  DestroyRef,
  effect,
  ElementRef,
  inject,
  Injector,
  input,
  output,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { outputToObservable, toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { EMPTY, filter, map, Subscription } from 'rxjs';
import { KcIconCommandDirective } from '../../core/icon-command/kc-icon-command.directive';
import { KcShellHostService } from '../../core/shell/kc-shell-host.service';
import { KC_FRAME_MAIN_ID } from '../../frame/kc-frame.constants';
import { kcBarRoleStyle } from '../kc-bar-role-style.helper';
import { KcBarRoleName } from '../kc-bar-role.type';
import type { KcBarComponent } from '../kc-bar.component';
import { KcBarMove } from '../kc-bar-move.interface';
import { KcBarPointer } from '../kc-bar-pointer.interface';
import { KcBarDockAboveDirective } from './kc-bar-dock-above.directive';
import { KcBarDockCollapseService } from './kc-bar-dock-collapse.service';
import { KcBarDockContentDirective } from './kc-bar-dock-content.directive';
import { KcBarDockDrag } from './kc-bar-dock-drag.interface';
import { KcBarDockOffset } from './kc-bar-dock-offset.interface';
import { KcBarDockOverlayDirective } from './kc-bar-dock-overlay.directive';
import { KC_BAR_DOCK_HOME, clampBarDockOffset, dockOverlayPlacementOf, isBarDockHome, isClientWindowPath, shiftBarDockRect } from './kc-bar-dock-position.helper';
import { KcBarDockPositionService } from './kc-bar-dock-position.service';
import { KcBarDockRect } from './kc-bar-dock-rect.interface';
import { KcBarDockSpaceService } from './kc-bar-dock-space.service';
import { KcBarDockRegistry } from './kc-bar-dock-registry.interface';
import { KcBarDockSide } from './kc-bar-dock-side.type';
import { KcBarDock } from './kc-bar-dock.constants';
import { KC_BAR_DOCK } from './kc-bar-dock.token';

@Component({
  selector: 'kc-bar-dock',
  imports: [TranslateModule, NgComponentOutlet, NgTemplateOutlet, KcIconCommandDirective],
  providers: [{ provide: KC_BAR_DOCK, useExisting: KcBarDockComponent }],
  templateUrl: './kc-bar-dock.component.html',
  styleUrl: './kc-bar-dock.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '[class.kc-bar-dock-off]': '!shown()',
    '[class.kc-bar-dock-remote]': 'remote()',
    '[class.kc-bar-dock-over-dialog]': 'overDialog()',
    '(window:resize)': 'refit()',
    '(pointerdown)': 'onPointerDown($event)',
  },
})
export class KcBarDockComponent implements KcBarDockRegistry {
  readonly role = input.required<KcBarRoleName>();
  readonly roleName = input.required<string>();
  readonly overDialog = input(false);

  readonly folded = output<void>();
  readonly unfolded = output<void>();

  private readonly position = inject(KcBarDockPositionService);
  private readonly collapseState = inject(KcBarDockCollapseService);
  private readonly space = inject(KcBarDockSpaceService);
  private readonly shellHost = inject(KcShellHostService);
  private readonly location = inject(Location);
  private readonly injector = inject(Injector);
  private readonly hostElement = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private readonly path = toSignal(
    (inject(Router, { optional: true })?.events ?? EMPTY).pipe(
      filter((event) => event instanceof NavigationEnd),
      map(() => this.location.path()),
    ),
    { initialValue: this.location.path() },
  );

  protected readonly content = contentChild(KcBarDockContentDirective);
  protected readonly above = contentChild(KcBarDockAboveDirective);
  protected readonly overlay = contentChild(KcBarDockOverlayDirective);
  private readonly bubble = viewChild<ElementRef<HTMLElement>>('bubble');
  private readonly contentBox = viewChild<ElementRef<HTMLElement>>('contentBox');
  private readonly bar = signal<KcBarComponent | null>(null);
  private readonly side = signal<KcBarDockSide>('above');

  readonly shown = computed(() => !this.shellHost.isHosted() && !isClientWindowPath(this.path()));
  /** While the frame draws the bar, this dock only holds what the app placed around it, unfolded and at its home place. */
  protected readonly remote = computed(() => this.bar()?.remoteActive() === true);
  readonly collapsed = computed(() => !this.remote() && this.collapseState.collapsed());
  readonly overlaySide = this.side.asReadonly();
  protected readonly roleStyle = computed(() => kcBarRoleStyle(this.role()));

  private applied: KcBarDockOffset = KC_BAR_DOCK_HOME;
  private drag: KcBarDockDrag | null = null;
  private dragMoved = false;
  private pressPending = false;
  private dragEndedAt: number | null = null;

  constructor() {
    effect(() => {
      this.shown();
      this.collapsed();
      this.bar();
      untracked(() => afterNextRender(() => this.refit(), { injector: this.injector }));
    });
    this.followSize();
  }

  attach(bar: KcBarComponent): () => void {
    if (untracked(this.bar) !== null) return () => undefined;
    const subscriptions = new Subscription();
    subscriptions.add(outputToObservable(bar.moveStarted).subscribe(() => this.onMoveStarted()));
    subscriptions.add(outputToObservable(bar.pointerMoved).subscribe((pointer) => this.onPointerMoved(pointer)));
    subscriptions.add(outputToObservable(bar.pointerEnded).subscribe(() => this.onPointerEnded()));
    subscriptions.add(outputToObservable(bar.movedBy).subscribe((move) => this.onMovedBy(move)));
    subscriptions.add(outputToObservable(bar.moveHomeRequested).subscribe(() => this.onMoveHome()));
    subscriptions.add(outputToObservable(bar.moveResetRequested).subscribe(() => this.onMoveReset()));
    subscriptions.add(outputToObservable(bar.foldRequested).subscribe(() => this.fold()));
    this.bar.set(bar);
    return () => {
      subscriptions.unsubscribe();
      this.drag = null;
      this.bar.set(null);
    };
  }

  refit(): void {
    if (this.shown()) this.place(this.collapsed() || this.remote() ? KC_BAR_DOCK_HOME : this.position.offset());
    this.reportSpace();
  }

  fold(): void {
    if (this.collapsed()) return;
    this.collapseState.collapse();
    this.folded.emit();
    afterNextRender(() => this.bubble()?.nativeElement.focus(), { injector: this.injector });
  }

  expand(): void {
    if (!this.collapsed()) return;
    this.collapseState.expand();
    this.unfolded.emit();
  }

  protected open(): void {
    this.expand();
    afterNextRender(() => this.bar()?.focusField(), { injector: this.injector });
  }

  protected onPointerDown(event: PointerEvent): void {
    if (!this.pressPending) return;
    this.pressPending = false;
    event.preventDefault();
    this.drag = { pointerId: event.pointerId, startX: event.clientX, startY: event.clientY, origin: this.applied };
    this.dragMoved = false;
  }

  private onMoveStarted(): void {
    this.pressPending = true;
    this.dragEndedAt = null;
  }

  private onPointerMoved(pointer: KcBarPointer): void {
    const drag = this.drag;
    if (drag === null || pointer.pointerId !== drag.pointerId) return;
    if (pointer.clientX !== drag.startX || pointer.clientY !== drag.startY) this.dragMoved = true;
    this.position.moveTo(this.place({ x: drag.origin.x + pointer.clientX - drag.startX, y: drag.origin.y + pointer.clientY - drag.startY }));
  }

  private onPointerEnded(): void {
    if (this.drag === null) return;
    this.dragEndedAt = this.dragMoved ? performance.now() : null;
    this.drag = null;
    this.position.commit();
  }

  private onMovedBy(move: KcBarMove): void {
    this.position.moveTo(this.place({ x: this.applied.x + move.dx, y: this.applied.y + move.dy }));
    this.position.commit();
  }

  private onMoveHome(): void {
    this.dragEndedAt = null;
    this.resetPosition();
  }

  private onMoveReset(): void {
    const afterDrag = this.dragEndedAt !== null && performance.now() - this.dragEndedAt < KcBarDock.DOUBLE_CLICK_GUARD_MS;
    this.dragEndedAt = null;
    if (!afterDrag) this.resetPosition();
  }

  private resetPosition(): void {
    this.position.reset();
    this.place(KC_BAR_DOCK_HOME);
  }

  private followSize(): void {
    const observer = typeof ResizeObserver === 'undefined' ? null : new ResizeObserver(() => this.refit());
    observer?.observe(this.hostElement);
    inject(DestroyRef).onDestroy(() => {
      observer?.disconnect();
      this.space.report(null);
    });
  }

  private reportSpace(): void {
    const height = this.shown() ? Math.ceil(this.hostElement.getBoundingClientRect().height) : 0;
    this.space.report(height > 0 ? height : null);
  }

  private bounds(): KcBarDockRect {
    const area = this.hostElement.ownerDocument.getElementById(KC_FRAME_MAIN_ID);
    if (area === null) return { left: 0, top: 0, right: globalThis.innerWidth, bottom: globalThis.innerHeight };
    const rect = area.getBoundingClientRect();
    return { left: rect.left, top: rect.top, right: rect.right, bottom: rect.bottom };
  }

  private target(): HTMLElement | undefined {
    if (this.collapsed()) return this.bubble()?.nativeElement;
    const box = this.contentBox()?.nativeElement;
    return box?.querySelector<HTMLElement>(KcBarDock.ROW_SELECTOR) ?? box;
  }

  private place(desired: KcBarDockOffset): KcBarDockOffset {
    const target = this.target();
    if (target === undefined) return this.applied;
    const bounds = this.bounds();
    const base = shiftBarDockRect(target.getBoundingClientRect(), { x: -this.applied.x, y: -this.applied.y });
    const next = clampBarDockOffset(desired, base, bounds);
    this.applied = next;
    this.hostElement.style.transform = isBarDockHome(next) ? '' : `translate(${next.x}px, ${next.y}px)`;
    const placement = dockOverlayPlacementOf(shiftBarDockRect(base, next), bounds);
    this.side.set(placement.side);
    this.hostElement.style.setProperty(KcBarDock.OVERLAY_SPACE_VARIABLE, `${Math.round(placement.space)}px`);
    return next;
  }
}
