// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The message channel between a page and the client shell (contract 2). Nothing is sent and no listener is registered with an
 * older contract, without window.chrome.webview or in a plain browser. A page that takes part calls start once per loaded
 * document: the listener is registered first and the shell learns a moment later that the page listens. A page that listens must
 * handle what the shell posts, so only KcSectionJumpService (main window) and KcHandOverTargetService (bar window) call start.
 * The reserved addresses keep the page, so loading one never asks about unsaved input.
 * @param listening - start ran in a page that can take part
 * @param self - The role of this page's app as the shell last named it, or null before the first roles message
 * @param roles - The installed apps as the shell last listed them, or null before the first roles message
 * @param switchesRole - The shell announced that it switches the role on request
 * @param followsMicrophone - The shell announced that it takes a microphone that is on along to the next bar
 * @param isBar - This document is the bar page
 * @param oneBar - The frame has one bar and one chat window for all apps; self is then the app the frame says is in front
 * @param sharesAppearance - The shell announced that it shares theme and language between the apps
 * @param path - A reserved address of the shell; loading it sends a signal and is cancelled by the shell. navigate needs start;
 *   signal also works in a window that does not listen
 * @param run - Given to afterListen: runs once the shell was told that this page listens, never in the same task as that
 * @param listener - Receives every known message until the returned function is called
 */
import { DOCUMENT } from '@angular/common';
import { inject, Injectable, signal } from '@angular/core';
import { KcKeepPageService } from './kc-keep-page.service';
import { kcShellContract, kcShellFollowsMicrophone, kcShellHasHouse, kcShellOpensItems, kcShellOpensItemsFromPanel, kcShellPassesConfirm, kcShellPassesSignIn, kcShellSharesAppearance, kcShellShowsOneBar, kcShellSwitchesRole } from './kc-shell-host.helper';
import {
  KC_SHELL_LISTEN_DELAY_MS,
  KC_SHELL_LISTEN_PATH,
  KC_SHELL_MESSAGE_CONTRACT,
  KC_SHELL_MESSAGE_EVENT,
  KC_SHELL_MICROPHONE_PATH,
  KC_SHELL_ROLES_PATH,
  KC_SHELL_STATE_NONE,
  KC_SHELL_STATE_OFF,
  KC_SHELL_STATE_ON,
  KC_SHELL_STATE_PARAM,
} from './kc-shell-bridge.constants';
import { KC_SECTION_OPEN_PATH, KC_SHELL_BAR_PATH } from './kc-shell.constants';
import { KcShellMessageType } from './kc-shell-message.constants';
import { KcShellMessage } from './kc-shell-message.type';
import { isKcShellAppRole } from './kc-shell-app-role.helper';
import { KcShellRoleName } from './kc-shell-role-name.type';
import { KcShellRole } from './kc-shell-role.interface';
import { parseShellMessage } from './parse-shell-message.helper';

type MessageListener = (message: KcShellMessage) => void;
type Webview = Pick<EventTarget, 'addEventListener'>;

@Injectable({ providedIn: 'root' })
export class KcShellBridgeService {
  private readonly view = inject(DOCUMENT).defaultView;
  private readonly keptPage = inject(KcKeepPageService);
  private readonly listeners = new Set<MessageListener>();
  private readonly started = signal(false);
  private readonly waitingForListen: (() => void)[] = [];
  private announced = false;
  private openPath: string | null = null;
  private readonly selfValue = signal<KcShellRoleName | null>(null);
  private readonly rolesValue = signal<readonly KcShellRole[] | null>(null);
  private readonly navValue = signal<Extract<KcShellMessage, { type: 'nav' }> | null>(null);

  readonly listening = this.started.asReadonly();
  readonly self = this.selfValue.asReadonly();
  readonly roles = this.rolesValue.asReadonly();
  readonly nav = this.navValue.asReadonly();

  start(): void {
    const webview = this.webview();
    if (this.started() || webview === null) return;
    webview.addEventListener(KC_SHELL_MESSAGE_EVENT, (event) => this.receive((event as MessageEvent).data));
    this.started.set(true);
    setTimeout(() => {
      this.navigate(KC_SHELL_LISTEN_PATH);
      this.announced = true;
      this.waitingForListen.splice(0).forEach((run) => this.later(run));
    }, KC_SHELL_LISTEN_DELAY_MS);
  }

  afterListen(run: () => void): void {
    if (this.announced) this.later(run);
    else this.waitingForListen.push(run);
  }

  requestRoles(): void {
    this.navigate(KC_SHELL_ROLES_PATH);
  }

  sharesAppearance(): boolean {
    return this.webview() !== null && kcShellSharesAppearance(this.view);
  }

  passesSignIn(): boolean {
    return this.webview() !== null && kcShellPassesSignIn(this.view);
  }

  passesConfirm(): boolean {
    return this.webview() !== null && kcShellPassesConfirm(this.view);
  }

  hasHouse(): boolean {
    return this.webview() !== null && kcShellHasHouse(this.view);
  }

  opensItems(): boolean {
    return this.webview() !== null && kcShellOpensItems(this.view);
  }

  opensItemsFromPanel(): boolean {
    return this.webview() !== null && kcShellOpensItemsFromPanel(this.view);
  }

  followsMicrophone(): boolean {
    return this.webview() !== null && kcShellFollowsMicrophone(this.view);
  }

  /** True in the frame's own bar and chat window, one for all apps. */
  oneBar(): boolean {
    return this.webview() !== null && kcShellShowsOneBar(this.view);
  }

  isBar(): boolean {
    return this.view?.location?.pathname === KC_SHELL_BAR_PATH;
  }

  reportMicrophone(on: boolean | null): void {
    const state = on === null ? KC_SHELL_STATE_NONE : on ? KC_SHELL_STATE_ON : KC_SHELL_STATE_OFF;
    this.navigate(`${KC_SHELL_MICROPHONE_PATH}?${KC_SHELL_STATE_PARAM}=${state}`);
  }

  switchesRole(): boolean {
    return kcShellSwitchesRole(this.view);
  }

  navigate(path: string): void {
    if (this.started()) this.signal(path);
  }

  /** The last address by which this page asked the shell to open something in another place; null before the first. */
  lastOpenPath(): string | null {
    return this.openPath;
  }

  signal(path: string): void {
    if (path.startsWith(KC_SECTION_OPEN_PATH)) this.openPath = path;
    if (this.webview() !== null) this.keptPage.run(() => this.view?.location.assign(path));
  }

  origin(): string {
    return this.view?.location?.origin ?? '';
  }

  onMessage(listener: MessageListener): () => void {
    this.listeners.add(listener);
    return () => this.listeners.delete(listener);
  }

  private later(run: () => void): void {
    setTimeout(run, KC_SHELL_LISTEN_DELAY_MS);
  }

  private webview(): Webview | null {
    if ((kcShellContract(this.view) ?? 0) < KC_SHELL_MESSAGE_CONTRACT) return null;
    const chrome = (this.view as { chrome?: { webview?: Webview } }).chrome;
    return chrome?.webview ?? null;
  }

  private receive(data: unknown): void {
    const message = parseShellMessage(data);
    if (message === null) return;
    if (message.type === KcShellMessageType.ROLES) {
      // In the one bar this page's app is the one the frame says is in front; a role list names the frame's house as itself.
      if (!this.oneBar()) this.selfValue.set(isKcShellAppRole(message.self) ? message.self : null);
      this.rolesValue.set(message.roles);
    }
    if (message.type === KcShellMessageType.FRONT && this.oneBar()) this.selfValue.set(message.role);
    if (message.type === KcShellMessageType.NAV) this.navValue.set(message);
    this.listeners.forEach((listener) => listener(message));
  }
}
