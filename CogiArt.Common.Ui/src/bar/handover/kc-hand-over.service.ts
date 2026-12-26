// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Hands the text of this page's bar over to the bar of another app through the client shell, one hand-over at a time. A running
 * recording ends first and its text is waited for; the limits are checked before anything is loaded; the field keeps its text
 * until the shell reports that the other bar took it, and then loses only what was sent. A recording that fails while it is waited
 * for stops the hand-over (an empty recognition does not). A plain browser sends nothing.
 * @param source - The bar (KcBarComponent) whose text goes
 * @param to - The role that shall take it
 * @param mode - send (Enter) or move (click on the role icon)
 * @param targetName - The name of the other app for the failure text, when the shell's list does not carry it
 * @param pending - A hand-over is running; the app keeps Enter from sending meanwhile
 * @param failureKey - i18n key of why the last hand-over did not happen, short enough for the bar, or null
 * @param failureDetailKey - i18n key of the long form of that text, for the title and for screen readers, or null
 * @param failureParams - The values of that text (the name of the other app)
 * @param availableRoles - The roles a text can go to, this page's own first, for guessRole; empty before the shell listed them
 * @param switchableRoles - The roles the shell can switch to without a text: every answering one, this page's own first, also
 *   without handover; empty unless the shell announces switchesRole or has one bar (oneBar), where a switch never takes text
 *   along. An app switches with an empty field and sends a move otherwise
 * @param pressRole - The role symbol was used: an empty field (after a running recording) or a target that takes no text switches
 *   the role (result switched, the text stays here), otherwise the text is moved; a shell that cannot switch always moves
 * @param switchTo - Loads the switch address for one of switchableRoles; the shell cancels it and reports only a failure, which
 *   appears in failureKey and failureParams
 */
import { ApplicationRef, computed, effect, EnvironmentInjector, inject, Injectable, signal } from '@angular/core';
import { KC_SHELL_FRONT_PATH, KC_SHELL_FRONT_ROLE_PARAM } from '../../core/shell/kc-shell.constants';
import { isKcShellAppRole, KcShellBridgeService, KcShellHandOverMode, KcShellHandOverModeName, KcShellHandOverStatus, KcShellMessageType, KcShellRoleState } from '../../core';
import { SpeechInputController } from '../../speech/input/speech-input.controller';
import { KcBarRoleName } from '../kc-bar-role.type';
import { KC_BAR_PHASE_IDLE, KC_BAR_PHASE_RECORDING, KC_BAR_PHASE_STARTING } from '../kc-bar.constants';
import { runsText } from '../provenance/kc-bar-run-text.helper';
import { handOverAddress, withinHandOverLimits } from './hand-over-address.helper';
import { KC_FAILURE_DETAIL_SUFFIX, KC_HANDOVER_DICTATION_TIMEOUT_MS, KC_HANDOVER_RESULT_TIMEOUT_MS, KC_SWITCH_PATH, KC_SWITCH_TO_PARAM } from './kc-hand-over.constants';
import { KC_SWITCH_FAILED_KEY, KC_SWITCH_FAILURE_KEYS, KC_SWITCH_NAMELESS_KEY } from './kc-switch-failure-keys.constants';
import { KC_HANDOVER_FAILURE_KEYS, KC_HANDOVER_NAMELESS_KEY, KC_HANDOVER_NAMELESS_REASONS } from './kc-hand-over-failure-keys.constants';
import { KC_HANDOVER_ID } from './kc-hand-over-id.token';
import { KcHandOverOutcome } from './kc-hand-over-outcome.type';
import { KcHandOverReasons, KcHandOverResults } from './kc-hand-over-reason.constants';
import { KcHandOverReason } from './kc-hand-over-reason.type';
import { KcHandOverSource } from './kc-hand-over-source.interface';

const NO_PARAMS: Readonly<Record<string, string>> = {};

@Injectable({ providedIn: 'root' })
export class KcHandOverService {
  private readonly bridge = inject(KcShellBridgeService);
  private readonly newId = inject(KC_HANDOVER_ID);
  private readonly application = inject(ApplicationRef);
  private readonly injector = inject(EnvironmentInjector);
  private readonly running = signal(false);
  private readonly failure = signal<string | null>(null);
  private readonly params = signal(NO_PARAMS);

  readonly pending = this.running.asReadonly();
  readonly failureKey = this.failure.asReadonly();
  readonly failureParams = this.params.asReadonly();
  readonly failureDetailKey = computed(() => {
    const key = this.failure();
    return key === null ? null : `${key}${KC_FAILURE_DETAIL_SUFFIX}`;
  });
  readonly availableRoles = computed<readonly KcBarRoleName[]>(() => {
    const self = this.bridge.self();
    const roles = this.bridge.roles();
    if (!isKcShellAppRole(self) || roles === null) return [];
    // The one bar of a frame hands nothing over: what was begun stays with its app.
    if (this.bridge.oneBar()) return [self];
    const own = roles.find((entry) => entry.role === self);
    const others = own?.handover === false ? [] : roles.filter((entry) => entry.role !== self && entry.handover && entry.state === KcShellRoleState.ANSWERS);
    return [self, ...others.map((entry) => entry.role).filter(isKcShellAppRole)];
  });

  readonly switchableRoles = computed<readonly KcBarRoleName[]>(() => {
    const self = this.bridge.self();
    const roles = this.bridge.roles();
    if (!isKcShellAppRole(self) || roles === null || !(this.bridge.switchesRole() || this.bridge.oneBar())) return [];
    const others = roles.filter((entry) => entry.role !== self && entry.state === KcShellRoleState.ANSWERS);
    return [self, ...others.map((entry) => entry.role).filter(isKcShellAppRole)];
  });

  constructor() {
    this.bridge.onMessage((message) => {
      if (message.type === KcShellMessageType.SWITCH_RESULT) this.failSwitch(message.to, message.reason);
    });
  }

  switchTo(to: KcBarRoleName): void {
    if (this.running() || to === this.bridge.self() || !this.switchableRoles().includes(to)) return;
    this.clearFailure();
    this.bridge.navigate(this.bridge.oneBar() ? `${KC_SHELL_FRONT_PATH}?${KC_SHELL_FRONT_ROLE_PARAM}=${to}` : `${KC_SWITCH_PATH}?${KC_SWITCH_TO_PARAM}=${to}`);
  }

  async pressRole(source: KcHandOverSource, to: KcBarRoleName, targetName?: string): Promise<KcHandOverOutcome> {
    if (!this.bridge.listening()) return KcHandOverResults.UNSUPPORTED;
    if (this.running()) return KcHandOverReasons.BUSY;
    if (to !== this.bridge.self() && this.switchableRoles().includes(to)) {
      const takesNoText = this.bridge.roles()?.find((entry) => entry.role === to)?.handover === false;
      const empty = takesNoText || this.bridge.oneBar() ? true : await this.fieldEmpty(source);
      if (typeof empty !== 'boolean') {
        this.fail(empty, to, targetName);
        return empty;
      }
      if (empty) {
        this.switchTo(to);
        return KcHandOverResults.SWITCHED;
      }
    }
    return this.send(source, to, KcShellHandOverMode.MOVE, targetName);
  }

  async send(source: KcHandOverSource, to: KcBarRoleName, mode: KcShellHandOverModeName, targetName?: string): Promise<KcHandOverOutcome> {
    if (!this.bridge.listening()) return KcHandOverResults.UNSUPPORTED;
    if (this.running()) return KcHandOverReasons.BUSY;
    this.running.set(true);
    this.clearFailure();
    try {
      const outcome = await this.attempt(source, to, mode);
      if (!this.isResult(outcome)) this.fail(outcome, to, targetName);
      return outcome;
    } finally {
      this.running.set(false);
    }
  }

  clearFailure(): void {
    this.failure.set(null);
    this.params.set(NO_PARAMS);
  }

  private async fieldEmpty(source: KcHandOverSource): Promise<boolean | KcHandOverReason> {
    const speech = source.speech();
    this.running.set(true);
    this.clearFailure();
    try {
      const lost = speech === null ? null : await this.dictationLost(speech);
      if (lost !== null) return lost;
      return runsText(source.handOut()) === '';
    } finally {
      this.running.set(false);
    }
  }

  private async attempt(source: KcHandOverSource, to: KcBarRoleName, mode: KcShellHandOverModeName): Promise<KcHandOverOutcome> {
    const speech = source.speech();
    const lost = speech === null ? null : await this.dictationLost(speech);
    if (lost !== null) return lost;
    const runs = source.handOut();
    if (runsText(runs) === '') return KcHandOverResults.EMPTY;
    const id = this.newId();
    const address = handOverAddress(id, to, mode, runs);
    if (!withinHandOverLimits(runs, address, this.bridge.origin())) return KcHandOverReasons.TOO_LONG;
    const outcome = this.result(id);
    this.bridge.navigate(address);
    const answer = await outcome;
    if (answer === KcHandOverResults.TAKEN) source.release(runs);
    return answer;
  }

  /** Ends a running recording and waits for its text. A reason means the spoken part would be missing, so nothing is handed over. */
  private async dictationLost(speech: SpeechInputController): Promise<KcHandOverReason | null> {
    // A microphone that has not started yet has heard nothing: giving it up here is no loss.
    if (speech.phase() === KC_BAR_PHASE_STARTING) speech.cancel();
    const failuresBefore = speech.failures();
    if (speech.phase() === KC_BAR_PHASE_RECORDING) speech.toggle();
    if (speech.phase() !== KC_BAR_PHASE_IDLE && !(await this.idle(speech))) return KcHandOverReasons.SPEECH_TIMEOUT;
    if (speech.failures() !== failuresBefore) return KcHandOverReasons.SPEECH_FAILED;
    await new Promise((resolve) => setTimeout(resolve));
    this.application.tick();
    return null;
  }

  private idle(speech: SpeechInputController): Promise<boolean> {
    return new Promise((resolve) => {
      const finish = (arrived: boolean): void => {
        clearTimeout(timer);
        watcher.destroy();
        resolve(arrived);
      };
      const timer = setTimeout(() => finish(false), KC_HANDOVER_DICTATION_TIMEOUT_MS);
      const watcher = effect(
        () => {
          if (speech.phase() === KC_BAR_PHASE_IDLE) finish(true);
        },
        { injector: this.injector },
      );
    });
  }

  private result(id: string): Promise<KcHandOverReason | typeof KcHandOverResults.TAKEN> {
    return new Promise((resolve) => {
      const finish = (outcome: KcHandOverReason | typeof KcHandOverResults.TAKEN): void => {
        clearTimeout(timer);
        leave();
        resolve(outcome);
      };
      const leave = this.bridge.onMessage((message) => {
        if (message.type !== KcShellMessageType.HANDOVER_RESULT || message.id !== id) return;
        finish(message.status === KcShellHandOverStatus.TAKEN ? KcHandOverResults.TAKEN : this.reasonOf(message.reason));
      });
      const timer = setTimeout(() => finish(KcHandOverReasons.TIMEOUT), KC_HANDOVER_RESULT_TIMEOUT_MS);
    });
  }

  private reasonOf(reason: string | null): KcHandOverReason {
    return reason !== null && Object.hasOwn(KC_HANDOVER_FAILURE_KEYS, reason) ? (reason as KcHandOverReason) : KcHandOverReasons.FAILED;
  }

  private isResult(outcome: KcHandOverOutcome): outcome is (typeof KcHandOverResults)[keyof typeof KcHandOverResults] {
    return (Object.values(KcHandOverResults) as readonly string[]).includes(outcome);
  }

  private failSwitch(to: KcBarRoleName | null, reason: string | null): void {
    const name = this.bridge.roles()?.find((entry) => entry.role === to)?.name;
    this.params.set(name === undefined ? NO_PARAMS : { name });
    const known = reason !== null && Object.hasOwn(KC_SWITCH_FAILURE_KEYS, reason);
    const named = known ? KC_SWITCH_FAILURE_KEYS[reason] : KC_SWITCH_FAILED_KEY;
    this.failure.set(name === undefined ? KC_SWITCH_NAMELESS_KEY : named);
  }

  private fail(reason: KcHandOverReason, to: KcBarRoleName, targetName: string | undefined): void {
    const name = targetName ?? this.bridge.roles()?.find((entry) => entry.role === to)?.name;
    this.params.set(name === undefined ? NO_PARAMS : { name });
    const named = name !== undefined || KC_HANDOVER_NAMELESS_REASONS.has(reason);
    this.failure.set(named ? KC_HANDOVER_FAILURE_KEYS[reason] : KC_HANDOVER_NAMELESS_KEY);
  }
}
