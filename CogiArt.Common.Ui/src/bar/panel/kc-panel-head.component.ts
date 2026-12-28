// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The head of a conversation panel, the only one there is: drawn by kc-panel-frame in an app and by kc-outer-panel in a frame around
 * the apps. Symbol and name, the commands of the app, then all conversations, new conversation and the cross. Not exported.
 * @param role - The role whose icon stands before the name; null draws none (a list that belongs to no app)
 * @param actions - The app's own commands; content projected into the head stands before them
 * @param newLabel - The app's own word for the new-conversation command
 */
import { NgComponentOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { faListUl } from '@fortawesome/free-solid-svg-icons';
import { TranslateModule } from '@ngx-translate/core';
import { COMMAND_ICONS, KcIconCommandDirective } from '../../core';
import { KcFramePanelAction } from '../../frame/outside/kc-frame-panel-action.interface';
import { kcBarSymbol } from '../content/kc-bar-symbol.helper';
import { kcBarRoleStyle } from '../kc-bar-role-style.helper';
import { KcBarRoleName } from '../kc-bar-role.type';

@Component({
  selector: 'kc-panel-head',
  imports: [TranslateModule, NgComponentOutlet, FaIconComponent, KcIconCommandDirective],
  templateUrl: './kc-panel-head.component.html',
  styleUrl: './kc-panel-head.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcPanelHeadComponent {
  readonly role = input.required<KcBarRoleName | null>();
  readonly roleName = input.required<string>();
  readonly actions = input<readonly KcFramePanelAction[]>([]);
  readonly showAll = input(false);
  readonly showNew = input(false);
  readonly newDisabled = input(false);
  readonly newLabel = input<string>();
  readonly showClose = input(true);

  readonly actionChosen = output<string>();
  readonly allAsked = output<void>();
  readonly cleared = output<void>();
  readonly closed = output<void>();

  protected readonly icons = COMMAND_ICONS;
  protected readonly allIcon = faListUl;
  protected readonly symbol = kcBarSymbol;
  protected readonly roleStyle = computed(() => {
    const role = this.role();
    return role === null ? null : kcBarRoleStyle(role);
  });
}
