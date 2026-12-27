// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The rounded card around the content of a conversation panel: a head with the role icon in the role colour, the name, the app's own icon
 * commands (projected with kcPanelActions), the optional new-conversation command and the close cross, and a scroll area that keeps the newest entry at the bottom. In the write and conduct role the owner's own bubble takes the role colour. The content is entirely the app's; the frame only emits.
 * @param role - One of the neutral roles (listen, write, conduct, research); the icon comes from the same source as the bar
 * @param roleName - The app's own text for the role: shown in the head, tooltip of the role icon and accessible name of the panel
 * @param actions - The app's own commands in the head, as data; only these reach a head the frame around draws, projected ones do not
 * @param fill - True makes the card take the whole browser window but for a narrow edge (a panel page of its own)
 * @param showNew - True shows the bin command that asks for a new conversation
 * @param newLabel - The app's own word for that command
 * @param newDisabled - True keeps the bin command visible but not usable
 * @param showClose - False draws no close cross, and Escape does not close either (a panel page that is no window of its own)
 * In a frame's chat window that lists the conversations of every app, the head also offers that list.
 * @param showNotice - False leaves the shell notice to the app, which then shows and clears it itself
 * @param follow - False keeps the scroll position when content arrives instead of following it to the end
 * @param actionChosen - The key of the app's command that was used
 * @param cleared - The new-conversation command was used
 * @param closed - The close cross was used, or Escape was pressed (not held) inside the panel outside an input-method composition
 * In a chat window that draws the card and the head itself (chat.panel) the frame draws neither: it fills the place it is given, reports
 * what the head shows and does what is done there exactly as if its own command had been used. The scroll area stays here.
 * Inside a client shell that shares the appearance the panel listens to it and shows the shell's theme and language.
 * What the shell could not do (KcShellNoticeService) is shown as an alert under the head until the panel is closed or cleared, unless showNotice is false.
 * The scroll area follows new content to its end as long as the person has not scrolled up by more than KC_PANEL_FOLLOW_THRESHOLD pixels; scrolling back near the end follows again.
 * A panel that was hidden and is shown again stands at the end too, unless the person had scrolled up or follow is false.
 */
import { ChangeDetectionStrategy, Component, DestroyRef, effect, ElementRef, inject, input, output, untracked, viewChild } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { KcShellAppearanceService } from '../../appearance/kc-shell-appearance.service';
import { KcFrameAction } from '../../frame/outside/kc-frame-contract';
import { KC_FRAME_OUTSIDE } from '../../frame/outside/kc-frame-outside.token';
import { KcFramePanelAction } from '../../frame/outside/kc-frame-panel-action.interface';
import { KcShellNoticeService } from '../../core';
import { isCompositionKey } from '../kc-bar-composition-key.helper';
import { KcBarRoleName } from '../kc-bar-role.type';
import { KC_PANEL_ESCAPE_KEY, KC_PANEL_FOLLOW_THRESHOLD } from './kc-panel-frame.constants';
import { KcPanelHeadComponent } from './kc-panel-head.component';

@Component({
  selector: 'kc-panel-frame',
  imports: [TranslateModule, KcPanelHeadComponent],
  templateUrl: './kc-panel-frame.component.html',
  styleUrl: './kc-panel-frame.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '[class.card-outline]': '!steppedBack',
    '[class.kc-panel-outside]': 'steppedBack',
    '[class.kc-panel-fill]': '!steppedBack && fill()',
    '[attr.role]': "steppedBack ? null : 'region'",
    '[attr.data-role]': 'role()',
    '[attr.aria-label]': 'steppedBack ? null : roleName()',
    '(keydown)': 'onKeyDown($event)',
  },
})
export class KcPanelFrameComponent {
  readonly role = input.required<KcBarRoleName>();
  readonly roleName = input.required<string>();
  readonly actions = input<readonly KcFramePanelAction[]>([]);
  readonly fill = input(false);
  readonly showNew = input(false);
  readonly newDisabled = input(false);
  readonly newLabel = input<string>();
  readonly showClose = input(true);
  readonly showNotice = input(true);
  readonly follow = input(true);

  readonly actionChosen = output<string>();
  readonly cleared = output<void>();
  readonly closed = output<void>();

  private readonly scrollRef = viewChild.required<ElementRef<HTMLElement>>('scroll');
  private readonly outside = inject(KC_FRAME_OUTSIDE, { optional: true });
  protected readonly chat = this.outside?.chat;
  /** The window around draws the card and the head. */
  protected readonly steppedBack = this.chat?.panel !== undefined;
  protected readonly notice = inject(KcShellNoticeService).text;

  private following = true;
  private shown = true;

  constructor() {
    inject(KcShellAppearanceService).listenOnly();
    effect((onCleanup) => {
      const scroll = this.scrollRef().nativeElement;
      const observer = new MutationObserver(() => this.followEnd());
      observer.observe(scroll, { childList: true, subtree: true, characterData: true });
      const resized = typeof ResizeObserver === 'undefined' ? null : new ResizeObserver(() => this.onResize());
      resized?.observe(scroll);
      onCleanup(() => {
        observer.disconnect();
        resized?.disconnect();
      });
    });
    if (this.steppedBack) this.stepBack();
  }

  protected onScroll(): void {
    const scroll = this.scrollRef().nativeElement;
    // A hidden panel measures nothing, which would read as the end.
    if (scroll.clientHeight === 0) return;
    this.following = scroll.scrollHeight - scroll.scrollTop - scroll.clientHeight <= KC_PANEL_FOLLOW_THRESHOLD;
  }

  protected onKeyDown(event: Event): void {
    const keyEvent = event as KeyboardEvent;
    if (keyEvent.key === KC_PANEL_ESCAPE_KEY && this.showClose() && !keyEvent.repeat && !isCompositionKey(keyEvent)) {
      this.close();
    }
  }

  protected close(): void {
    this.dismissNotice();
    this.closed.emit();
  }

  protected clear(): void {
    this.dismissNotice();
    this.cleared.emit();
  }

  private stepBack(): void {
    effect(() => {
      const state = { showNew: this.showNew(), newDisabled: this.newDisabled(), newLabel: this.newLabel(), actions: this.actions() };
      untracked(() => this.chat!.panel!(state));
    });
    const stop = this.outside!.onAction((action) => {
      if (action.type === 'panel') this.run(action);
    });
    inject(DestroyRef).onDestroy(() => {
      stop();
      this.chat!.panel!(null);
    });
  }

  /** What the head around may have shown a moment too long is not done. */
  private run(action: Extract<KcFrameAction, { type: 'panel' }>): void {
    if (action.command === 'action') {
      if (this.actions().some((offered) => offered.key === action.key && offered.disabled !== true)) this.actionChosen.emit(action.key);
    } else if (action.command === 'close') this.close();
    else if (this.showNew() && !this.newDisabled()) this.clear();
  }

  private onResize(): void {
    const shown = this.scrollRef().nativeElement.clientHeight > 0;
    if (shown && !this.shown) this.followEnd();
    this.shown = shown;
  }

  private dismissNotice(): void {
    if (this.showNotice()) {
      this.notice.set(null);
    }
  }

  private followEnd(): void {
    if (this.follow() && this.following) {
      const scroll = this.scrollRef().nativeElement;
      scroll.scrollTop = scroll.scrollHeight;
    }
  }
}
