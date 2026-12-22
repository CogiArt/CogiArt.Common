// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Hands the text of this page's bar over to the bar of another app through the client shell, one hand-over at a time. A running
 * recording ends first and its text is waited for; the limits are checked before anything is loaded; the field keeps its text
 * until the shell reports that the other bar took it, and then loses only what was sent. A plain browser sends nothing.
 * @param source - The bar (KcBarComponent) whose text goes
 * @param to - The role that shall take it
 * @param mode - send (Enter) or move (click on the role icon)
 * @param targetName - The name of the other app for the failure text, when the shell's list does not carry it
 * @param pending - A hand-over is running; the app keeps Enter from sending meanwhile
 * @param failureKey - i18n key of why the last hand-over did not happen, or null
 * @param failureParams - The values of that text (the name of the other app)
 * @param availableRoles - The roles a text can go to, this page's own first, for guessRole; empty before the shell listed them
 */
import { ApplicationRef, computed, effect, EnvironmentInjector, inject, Injectable, signal } from '@angular/core';
import { KcShellBridgeService, KcShellHandOverModeName, KcShellHandOverStatus, KcShellMessageType, KcShellRoleState } from '../../core';
import { SpeechInputController } from '../../speech/input/speech-input.controller';
import { KcBarRoleName } from '../kc-bar-role.type';
import { KC_BAR_PHASE_IDLE, KC_BAR_PHASE_RECORDING, KC_BAR_PHASE_STARTING } from '../kc-bar.constants';
import { runsText } from '../provenance/kc-bar-run-text.helper';
import { handOverAddress, withinHandOverLimits } from './hand-over-address.helper';
import { KC_HANDOVER_DICTATION_TIMEOUT_MS, KC_HANDOVER_RESULT_TIMEOUT_MS } from './kc-hand-over.constants';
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
  readonly availableRoles = computed<readonly KcBarRoleName[]>(() => {
    const self = this.bridge.self();
    const roles = this.bridge.roles();
    if (self === null || roles === null) return [];
    const own = roles.find((entry) => entry.role === self);
    const others = own?.handover === false ? [] : roles.filter((entry) => entry.role !== self && entry.handover && entry.state === KcShellRoleState.ANSWERS);
    return [self, ...others.map((entry) => entry.role)];
  });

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

  private async attempt(source: KcHandOverSource, to: KcBarRoleName, mode: KcShellHandOverModeName): Promise<KcHandOverOutcome> {
    const speech = source.speech();
    if (speech !== null && !(await this.dictationArrived(speech))) return KcHandOverReasons.SPEECH_TIMEOUT;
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

  private async dictationArrived(speech: SpeechInputController): Promise<boolean> {
    if (speech.phase() === KC_BAR_PHASE_RECORDING) speech.toggle();
    else if (speech.phase() === KC_BAR_PHASE_STARTING) speech.cancel();
    if (speech.phase() !== KC_BAR_PHASE_IDLE && !(await this.idle(speech))) return false;
    await new Promise((resolve) => setTimeout(resolve));
    this.application.tick();
    return true;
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

  private fail(reason: KcHandOverReason, to: KcBarRoleName, targetName: string | undefined): void {
    const name = targetName ?? this.bridge.roles()?.find((entry) => entry.role === to)?.name;
    this.params.set(name === undefined ? NO_PARAMS : { name });
    const named = name !== undefined || KC_HANDOVER_NAMELESS_REASONS.has(reason);
    this.failure.set(named ? KC_HANDOVER_FAILURE_KEYS[reason] : KC_HANDOVER_NAMELESS_KEY);
  }
}
