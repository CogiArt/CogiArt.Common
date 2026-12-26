// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The rounded card around the content of a conversation panel: a head with the role icon in the role colour, the name, the app's own icon
 * commands (projected with kcPanelActions), the optional new-conversation command and the close cross, and a scroll area that keeps the newest entry at the bottom. In the write and conduct role the owner's own bubble takes the role colour. The content is entirely the app's; the frame only emits.
 * @param role - One of the neutral roles (listen, write, conduct, research); the icon comes from the same source as the bar
 * @param roleName - The app's own text for the role: shown in the head, tooltip of the role icon and accessible name of the panel
 * @param showNew - True shows the bin command that asks for a new conversation
 * @param newDisabled - True keeps the bin command visible but not usable
 * @param showClose - False draws no close cross, and Escape does not close either (a panel page that is no window of its own)
 * In a frame's chat window that lists the conversations of every app, the head also offers that list.
 * @param showNotice - False leaves the shell notice to the app, which then shows and clears it itself
 * @param follow - False keeps the scroll position when content arrives instead of following it to the end
 * @param cleared - The new-conversation command was used
 * @param closed - The close cross was used, or Escape was pressed (not held) inside the panel outside an input-method composition
 * Inside a client shell that shares the appearance the panel listens to it and shows the shell's theme and language.
 * What the shell could not do (KcShellNoticeService) is shown as an alert under the head until the panel is closed or cleared, unless showNotice is false.
 * The scroll area follows new content to its end as long as the person has not scrolled up by more than KC_PANEL_FOLLOW_THRESHOLD pixels; scrolling back near the end follows again.
 */
import { ChangeDetectionStrategy, Component, computed, effect, ElementRef, inject, input, output, viewChild } from '@angular/core';
import { NgComponentOutlet } from '@angular/common';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { KcShellAppearanceService } from '../../appearance/kc-shell-appearance.service';
import { faListUl } from '@fortawesome/free-solid-svg-icons';
import { KC_FRAME_OUTSIDE } from '../../frame/outside/kc-frame-outside.token';
import { COMMAND_ICONS, KcIconCommandDirective, KcShellNoticeService } from '../../core';
import { isCompositionKey } from '../kc-bar-composition-key.helper';
import { KC_BAR_ROLE_STYLES } from '../kc-bar-role.constants';
import { KcBarRoleName } from '../kc-bar-role.type';
import { KC_PANEL_ESCAPE_KEY, KC_PANEL_FOLLOW_THRESHOLD } from './kc-panel-frame.constants';

@Component({
  selector: 'kc-panel-frame',
  imports: [TranslateModule, NgComponentOutlet, FaIconComponent, KcIconCommandDirective],
  templateUrl: './kc-panel-frame.component.html',
  styleUrl: './kc-panel-frame.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    class: 'card-outline',
    role: 'region',
    '[attr.data-role]': 'role()',
    '[attr.aria-label]': 'roleName()',
    '(keydown)': 'onKeyDown($event)',
  },
})
export class KcPanelFrameComponent {
  readonly role = input.required<KcBarRoleName>();
  readonly roleName = input.required<string>();
  readonly showNew = input(false);
  readonly newDisabled = input(false);
  readonly showClose = input(true);
  readonly showNotice = input(true);
  readonly follow = input(true);

  readonly cleared = output<void>();
  readonly closed = output<void>();

  private readonly scrollRef = viewChild.required<ElementRef<HTMLElement>>('scroll');
  protected readonly icons = COMMAND_ICONS;
  protected readonly allIcon = faListUl;
  protected readonly chat = inject(KC_FRAME_OUTSIDE, { optional: true })?.chat;
  protected readonly notice = inject(KcShellNoticeService).text;
  protected readonly roleStyle = computed(() => {
    const style = (KC_BAR_ROLE_STYLES as Record<string, (typeof KC_BAR_ROLE_STYLES)[KcBarRoleName] | undefined>)[this.role()];
    if (style === undefined) {
      throw new Error(`Unknown bar role "${this.role()}"; expected one of: ${Object.keys(KC_BAR_ROLE_STYLES).join(', ')}`);
    }
    return style;
  });

  private following = true;

  constructor() {
    inject(KcShellAppearanceService).listenOnly();
    effect((onCleanup) => {
      const scroll = this.scrollRef().nativeElement;
      const observer = new MutationObserver(() => this.followEnd());
      observer.observe(scroll, { childList: true, subtree: true, characterData: true });
      onCleanup(() => observer.disconnect());
    });
  }

  protected onScroll(): void {
    const scroll = this.scrollRef().nativeElement;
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
