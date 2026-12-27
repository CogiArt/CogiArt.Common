// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The one card and head a frame draws around the chat pages of its apps, so both stay while the apps change. The apps are its content.
 * It decides nothing: what is done in the head is asked of the app in front, which asks its questions and closes as it always does.
 * @param role - The role of the app in front; null draws no symbol (a list that belongs to no app)
 * @param roleName - The name in the head and of the region
 * @param state - What the app in front reports about its panel; null leaves the name and the cross; no app
 *   listens then, so the frame closes the panel itself
 * @param showAll - True offers the list of all conversations
 * @param plain - True draws neither card nor head, for an app that still brings its own; the content stays the same elements
 * @param asked - What the app in front is asked to do, ready for its handle
 * @param escaped - Escape was pressed in the head. The event ends there, so an app that listens on the page does not close a second time;
 *   Escape in the content belongs to the content
 */
import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { isCompositionKey } from '../../bar/kc-bar-composition-key.helper';
import { KcBarRoleName } from '../../bar/kc-bar-role.type';
import { KC_PANEL_ESCAPE_KEY } from '../../bar/panel/kc-panel-frame.constants';
import { KcPanelHeadComponent } from '../../bar/panel/kc-panel-head.component';
import { KcFrameAction, KcFramePanelState } from '../outside/kc-frame-contract';

@Component({
  selector: 'kc-outer-panel',
  imports: [KcPanelHeadComponent],
  templateUrl: './kc-outer-panel.component.html',
  styleUrl: './kc-outer-panel.component.scss',
  host: { '[class.kc-outer-panel-plain]': 'plain()' },
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcOuterPanelComponent {
  readonly role = input.required<KcBarRoleName | null>();
  readonly roleName = input.required<string>();
  readonly state = input<KcFramePanelState | null>(null);
  readonly showAll = input(false);
  readonly plain = input(false);

  readonly asked = output<KcFrameAction>();
  readonly allAsked = output<void>();
  readonly escaped = output<void>();

  protected onKeyDown(event: KeyboardEvent): void {
    if (event.key !== KC_PANEL_ESCAPE_KEY) return;
    event.stopPropagation();
    if (!event.repeat && !isCompositionKey(event)) this.escaped.emit();
  }
}
