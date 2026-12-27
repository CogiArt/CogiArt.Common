// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One line of a conversation in the shared look: a round symbol (a person for an own message, the app's role icon for an answer)
 * beside a bubble, own messages on the end side in the role colour. Only the look is shared; the text, the cards and the data stay
 * with the app. Projected content goes into the bubble, elements marked kcChatActions below it. For content that brings its own
 * surface, such as a card, plain leaves the bubble away: the content stands beside the symbol as it is, the time below it. The
 * component injects nothing and brings no texts of its own.
 * @param appRole - The role of the app (listen, write, conduct, research): its icon and the colour of the own bubble
 * @param roleLabel - The app's translated name of who speaks, visually hidden, for screen readers
 * @param own - True for a message of the person who uses the app
 * @param time - The time as the app formatted it; without it no time is shown
 * @param timeIso - The same moment in ISO form for the datetime attribute
 * @param plain - True for content that needs no bubble around it
 */
import { NgComponentOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { faUser } from '@fortawesome/free-solid-svg-icons';
import { kcBarRoleStyle } from '../kc-bar-role-style.helper';
import { KcBarRoleName } from '../kc-bar-role.type';

@Component({
  selector: 'kc-chat-line',
  imports: [NgComponentOutlet, FaIconComponent],
  templateUrl: './kc-chat-line.component.html',
  styleUrl: './kc-chat-line.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    class: 'kc-chat-line',
    '[class.kc-chat-line-own]': 'own()',
    '[class.kc-chat-line-plain]': 'plain()',
    '[attr.data-role]': 'appRole()',
  },
})
export class KcChatLineComponent {
  readonly appRole = input.required<KcBarRoleName>();
  readonly roleLabel = input.required<string>();
  readonly own = input(false);
  readonly time = input<string | null>(null);
  readonly timeIso = input<string | null>(null);
  readonly plain = input(false);

  protected readonly ownerIcon = faUser;
  protected readonly appIcon = computed(() => kcBarRoleStyle(this.appRole()).icon);
}
