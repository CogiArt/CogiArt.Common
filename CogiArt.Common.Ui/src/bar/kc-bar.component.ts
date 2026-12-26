// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The frame of the shared input bar: a pill row with a thin border in the role colour and the role icon, grip, fold, the slots the app fills, the app's own field in the
 * default slot (drawn as a pill field over the app's own reset of border and background) and the conversation toggle. It never writes the text of the app's field, moves nothing itself and calls no server;
 * every decision is an output the app handles, with one exception: a text that only asks for another app (kcSwitchCommandTarget) is
 * not submitted; inside a client shell that can switch, the frame switches to that app and takes the text out of the field. The row is exposed through rowElement so the app can measure and place it.
 * An app may hand in what stands beside its field as plain data (content, see KcBarContent) instead of projecting it: buttons,
 * status lines, closed blocks and files, and the field's label, placeholder and length. contentCommand says which button or remove
 * was used, by its key; revealNewestItem scrolls the listed items to the last one.
 * @param role - One of the three neutral roles (listen, write, conduct)
 * @param roleName - The app's own text for the role: tooltip of the role icon and part of the row's accessible name
 * @param canFold - False disables the fold command
 * @param awaitingAnswer - The app waits for an answer (an open question or confirmation): a bare app name is then sent like any
 * other text, only a text that says to go there still switches (default false)
 * @param roleSwitchable - True makes the role icon a button named after the role that emits roleIconPressed; false (default) keeps it a plain image
 * @param roleIconPressed - The role icon button was used
 * @param conversationShown - Whether the conversation is shown (aria-expanded of the toggle; the toggle controls the projected kcBarTranscript element, whose own id is kept or generated)
 * @param showGrip - False does not render the grip (and its hint), so no move output fires; an app without a shell has nothing to move (default true)
 * @param showFold - False does not render the fold button (default true)
 * @param showConversation - False does not render the conversation toggle (default true)
 * @param ownSpeechMessage - False keeps the frame from drawing its own speech message and unreachable hint, for an app that draws its own microphone hint (default true; status lines the app projects into kcBarStatus no longer suppress it)
 * @param escapeScope - bar: Escape counts only when it comes from inside the bar; document: from anywhere on the page
 * @param foldRequested - The fold command was used
 * @param moveStarted - A press on the grip began (primary mouse button, or any primary pointer); carries the client position of that press (clientX, clientY). A keyboard never starts a move, the arrow keys only emit movedBy, so there is no keyboard start position
 * @param movedBy - A plain arrow key on the grip (Shift allowed; with Alt, Ctrl or Meta it is left to the browser and the system, neither moving nor swallowed) asks to move by a fixed step
 * @param moveHomeRequested - Home (without Alt, Ctrl or Meta) on the grip asks for the default position
 * @param moveResetRequested - A double click on the grip asks for the default position
 * @param moveReset - Deprecated: emits for Home AND for a double click, in step with moveHomeRequested and moveResetRequested, so an app written before the two distinct outputs keeps working; new code listens to the distinct outputs
 * @param pointerMoved - The captured pointer moved while dragging the grip
 * @param pointerEnded - The drag ended (release, cancel, lost capture or no button pressed); cancelled tells which
 * @param conversationToggled - The conversation toggle was used
 * @param speech - The app's SpeechInputController (provided where the bar lives); null or missing draws no microphone, so an app without speech stays usable
 * @param dictated - A recognised text, announced with its origin (Dictated, whatever the correction outcome) and the text before the model step; the frame never writes
 *   it anywhere: the app puts it into its own field through its kcBarField binding and announces it there with adopt
 * @param microphone - While the speech controller starts (the permission is asked) or sends (the recording is recognised), the microphone symbol is a spinning spinner with aria-busy and its own label; while it listens for an interruption (speech interruption, listening()) it has its own label and the active tone; a recording wins over both
 * @param microphoneLocked - True while an answer runs and the app wants no recording: no new recording begins (a permission still being asked is given up), the microphone icon is aria-disabled, a click, Enter or Space presses nothing, the space bar talks nothing and no speech interruption listens; a recording that already runs may go on, and the click ends it (the icon is not marked disabled then); busy keeps its own meaning (default false)
 * @param multiline - True when the app projects a textarea (Shift+Enter inserts a line break, Enter sends): the row then aligns the icons and buttons to the bottom edge of the field instead of centring them (default false). The field grows with its text when the app puts kcBarGrow on it (see KcBarFieldDirective)
 * @param holdToTalk - True only while the recognition is available, the talk mode is on and nothing is recording; the app binds it to the field
 *   (`[kcBarTalk]="bar.holdToTalk()"` on a template reference of the bar). The frame itself finds the kcBarField in its content and turns the field's
 *   talkStart, talkEnd and talkCancel into speech.talk(), speech.endTalk() and speech.cancel(), so the app wires nothing else
 * @param canSend - False disables the send button and keeps Enter from emitting submitted
 * @param busy - True swaps the send button for the stop button and keeps Enter from sending
 * @param submitted - The send button or Enter (without Shift, outside an input-method composition) was used while canSend; carries the text and the origin runs of the field at that moment
 * @param stopRequested - The stop button was used while busy
 * @param showSend - False renders no send button (default true); Stop still shows while the app is busy, Enter still sends
 * @param microphonePressed - The microphone button was used (click, Enter or Space), emitted after the speech controller was pressed and never while microphoneLocked; the app can react, for example by focusing its field (the class kc-bar-microphone stays, but the app needs no DOM lookup any more)
 * @param escaped - Escape was pressed within the escape scope while no recording ran and no input-method composition was active; Escape during a recording only cancels it
 * The speech message and the unreachable hint are drawn by the frame itself while ownSpeechMessage is true, next to whatever the app projects into the kcBarStatus slot; outside the client shell the speech message stands below the row, so the field keeps its width.
 * Inside a kc-bar-dock the bar connects its grip and fold command to the dock by itself; focusField puts the focus into its field.
 * handOut, takeOver and release pass text with its origins between this bar and another one (see KcHandOverService): handOut gives the
 * runs of the field, awaitEnterRelease makes the next Enter send on its release (for an app that shows the bar while Enter may still be held), takeOver appends runs to it and release removes what was handed over.
 * In the bar window of a client shell that announces followsMicrophone the frame reports whether the talk mode is on or off, and on
 * the shell's request after a switch between the apps does what a click on the microphone would do to reach that state
 * (speech.follow, then microphonePressed); switching on waits while the bar is locked or awaits an answer. See
 * KcBarMicrophoneFollowService. The app wires nothing.
 * With a speech controller the microphone is always drawn: while the recognition is not available it is aria-disabled (still focusable), a click presses nothing, and when the local speech service does not answer, the long hint is a popover on the microphone (hover, keyboard focus or click; Escape or a second click closes it; aria-describedby), never text in the row. Inside the client shell (KcShellHostService.isHosted()), whose window is only as high as the bar, there is no popover: the same hint is one shortened line inside the row (full text in its title, a live region, the button beside it), shown as long as the service does not answer, and the microphone is described by it. While the field has text and there is a button to offer, that line shows only the button (the text stays in its title and for screen readers); in a bar narrower than the narrow breakpoint it does so with an empty field too
 */
import { NgComponentOutlet, NgTemplateOutlet } from '@angular/common';
import { afterNextRender, afterRenderEffect, ChangeDetectionStrategy, Component, computed, contentChild, DestroyRef, effect, ElementRef, inject, Injector, input, output, Signal, signal, untracked, viewChild } from '@angular/core';
import { outputToObservable } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { faPaste } from '@fortawesome/free-solid-svg-icons';
import { TranslateModule } from '@ngx-translate/core';
import { COMMAND_ICONS, isKcShellAppRole, KC_SPEECH_SETTINGS_OPENER, KcIconCommandDirective, KcPageHoldService, KcRefuseHeldKeyDirective, KcShellBridgeService, KcShellHostService } from '../core';
import { SpeechInputController } from '../speech/input/speech-input.controller';
import { KcSpeechLocalUnreachableHintComponent } from '../speech/input/kc-speech-local-unreachable-hint.component';
import { SpeechLimits } from '../speech/shared/speech.constants';
import { kcBarRemote } from './remote/kc-bar-remote';
import { KcBarCommand, KcBarContent } from './content/kc-bar-content.interface';
import { KcBarFieldHintWriter } from './content/kc-bar-field-hint-writer';
import { kcBarSymbol } from './content/kc-bar-symbol.helper';
import { kcBarView } from './content/kc-bar-view.helper';
import { KcBarFieldDirective } from './field/kc-bar-field.directive';
import { kcSwitchCommandTarget } from './handover/kc-switch-command.helper';
import { KcHandOverService } from './handover/kc-hand-over.service';
import { isCompositionKey } from './kc-bar-composition-key.helper';
import { KcBarTranscriptDirective } from './kc-bar-transcript.directive';
import { KC_BAR_DOCK } from './dock/kc-bar-dock.token';
import { KcBarSubmission } from './kc-bar-submission.interface';
import { KcBarDictation } from './kc-bar-dictation.interface';
import { KcBarOrigin } from './provenance/kc-bar-origin.constants';
import { dictationOrigin } from './provenance/dictation-origin.helper';
import { KcBarEscapeScopeName } from './kc-bar-escape-scope.type';
import { KcBarMove } from './kc-bar-move.interface';
import { KcBarMoveStart } from './kc-bar-move-start.interface';
import { KcBarPointer } from './kc-bar-pointer.interface';
import { KcBarRoleName } from './kc-bar-role.type';
import { KcBarRun } from './provenance/kc-bar-run.interface';
import { kcBarRoleStyle } from './kc-bar-role-style.helper';
import { KcBarMicrophoneFollowService } from './kc-bar-microphone-follow.service';
import {
  KC_BAR_ESCAPE_KEY,
  KC_BAR_GRIP_HINT_ID_PREFIX,
  KC_BAR_SPEECH_HINT_ID_PREFIX,
  KC_BAR_GRIP_KEYSHORTCUTS,
  KC_BAR_GRIP_STEP,
  KC_BAR_PHASE_IDLE,
  KC_BAR_PHASE_RECORDING,
  KC_BAR_PHASE_SENDING,
  KC_BAR_PHASE_STARTING,
  KC_BAR_PRIMARY_BUTTON,
  KC_BAR_ROW_ID_PREFIX,
  KcBarEscapeScope,
  KcBarGripKey,
} from './kc-bar.constants';

let nextBarInstance = 0;

@Component({
  selector: 'kc-bar',
  imports: [TranslateModule, NgComponentOutlet, NgTemplateOutlet, FaIconComponent, KcIconCommandDirective, KcRefuseHeldKeyDirective, KcSpeechLocalUnreachableHintComponent],
  templateUrl: './kc-bar.component.html',
  styleUrl: './kc-bar.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class]': 'roleStyle().stripeClass', '[class.kc-bar-remote]': 'remoteActive()', '(document:keydown)': 'onDocumentKeyDown($event)', '(document:click)': 'onDocumentClick($event)' },
})
export class KcBarComponent {
  readonly role = input.required<KcBarRoleName>();
  readonly roleName = input.required<string>();
  readonly canFold = input(true);
  readonly conversationShown = input(false);
  readonly showGrip = input(true);
  readonly showFold = input(true);
  readonly showConversation = input(true);
  readonly showSend = input(true);
  readonly ownSpeechMessage = input(true);
  readonly escapeScope = input<KcBarEscapeScopeName>(KcBarEscapeScope.BAR);
  readonly speech = input<SpeechInputController | null>(null);
  readonly canSend = input(true);
  readonly busy = input(false);
  readonly microphoneLocked = input(false);
  readonly multiline = input(false);
  readonly roleSwitchable = input(false);
  readonly awaitingAnswer = input(false);
  readonly content = input<KcBarContent>({});
  /** True: a frame that draws the bar itself may take this one over (see kcBarRemote). */
  readonly remote = input(false);

  readonly roleIconPressed = output<void>();
  readonly foldRequested = output<void>();
  /** Files dropped on the field a frame draws for this bar. */
  readonly remoteFiles = output<readonly File[]>();
  readonly moveStarted = output<KcBarMoveStart>();
  readonly movedBy = output<KcBarMove>();
  readonly moveHomeRequested = output<void>();
  readonly moveResetRequested = output<void>();
  readonly moveReset = output<void>();
  readonly pointerMoved = output<KcBarPointer>();
  readonly pointerEnded = output<KcBarPointer>();
  readonly conversationToggled = output<void>();
  readonly escaped = output<void>();
  readonly dictated = output<KcBarDictation>();
  readonly submitted = output<KcBarSubmission>();
  readonly stopRequested = output<void>();
  readonly microphonePressed = output<void>();
  readonly contentCommand = output<KcBarCommand>();

  private readonly rowRef = viewChild.required<ElementRef<HTMLElement>>('row');
  private readonly gripRef = viewChild<ElementRef<HTMLElement>>('grip');
  readonly rowElement = computed(() => this.rowRef().nativeElement);
  private readonly fieldDirective = contentChild(KcBarFieldDirective);
  private readonly itemList = viewChild<ElementRef<HTMLOListElement>>('itemList');
  protected readonly view = computed(() => kcBarView(this.content()));
  protected readonly symbol = kcBarSymbol;
  protected readonly removeIcon = COMMAND_ICONS.remove;
  protected readonly pastedIcon = faPaste;
  private readonly transcriptDirective = contentChild(KcBarTranscriptDirective);

  readonly holdToTalk = computed(() => {
    const speech = this.speech();
    return !this.busy() && !this.microphoneLocked() && speech !== null && speech.available() && !speech.localUnreachable() && speech.talkMode() && speech.phase() === KC_BAR_PHASE_IDLE;
  });
  protected readonly microphoneShown = computed(() => this.speech() !== null);
  protected readonly microphoneAvailable = computed(() => this.speech()?.available() === true && this.speech()?.localUnreachable() !== true);
  protected readonly hintShown = computed(() => this.ownSpeechMessage() && (this.speech()?.localUnreachable() === true || this.speech()?.consentNeeded() === true || this.speech()?.choiceNeeded() === true));
  private readonly shellHost = inject(KcShellHostService);
  private readonly injector = inject(Injector);
  private readonly handOver = inject(KcHandOverService);
  private readonly bridge = inject(KcShellBridgeService);
  private readonly microphoneFollow = inject(KcBarMicrophoneFollowService);
  protected readonly hosted = computed(() => this.shellHost.isHosted());
  protected readonly hintLine = computed(() => this.hintShown() && this.hosted());
  protected readonly speechSettingsOffered = inject(KC_SPEECH_SETTINGS_OPENER, { optional: true }) !== null;
  protected readonly hintCompact = computed(() => this.speechSettingsOffered && (this.fieldDirective()?.kcBarField() ?? '') !== '');
  private readonly hintHover = signal(false);
  private readonly hintFocus = signal(false);
  private readonly hintPinned = signal(false);
  private readonly hintDismissed = signal(false);
  protected readonly hintOpen = computed(() => !this.hintLine() && !this.hintDismissed() && (this.hintHover() || this.hintFocus() || this.hintPinned()));
  protected readonly recording = computed(() => this.speech()?.phase() === KC_BAR_PHASE_RECORDING);
  protected readonly ownStatusShown = computed(() => this.speech() !== null && this.ownSpeechMessage());
  protected readonly levelBars = Array.from({ length: SpeechLimits.LEVEL_BAR_COUNT }, (_, index) => index);
  protected readonly levelMax = SpeechLimits.LEVEL_BAR_COUNT;
  protected readonly microphoneWorking = computed(() => {
    const phase = this.speech()?.phase();
    return phase === KC_BAR_PHASE_STARTING || phase === KC_BAR_PHASE_SENDING;
  });
  protected readonly microphoneListening = computed(() => this.speech()?.listening() === true);
  protected readonly microphoneTone = computed(() => {
    if (this.recording() || (!this.microphoneWorking() && this.microphoneListening())) {
      return 'active';
    }
    return this.speech()?.talkMode() === true ? 'attention' : 'default';
  });
  protected readonly microphoneOn = computed(() => this.recording() || this.speech()?.talkMode() === true);
  protected readonly microphoneLabel = computed(() => {
    const speech = this.speech();
    if (this.recording()) {
      return 'bar.microphone-stop';
    }
    if (speech?.phase() === KC_BAR_PHASE_STARTING) {
      return 'bar.microphone-starting';
    }
    if (speech?.phase() === KC_BAR_PHASE_SENDING) {
      return 'bar.microphone-sending';
    }
    if (this.microphoneListening()) {
      return 'bar.microphone-listening';
    }
    if (speech !== null && !this.microphoneAvailable()) {
      return speech.consentNeeded() ? 'bar.microphone-consent' : 'bar.microphone-unavailable';
    }
    if (speech?.talkModeOffered !== true) {
      return 'bar.microphone';
    }
    return speech.talkMode() ? 'bar.microphone-talk-mode-on' : 'bar.microphone-talk-mode-off';
  });

  protected readonly icons = COMMAND_ICONS;
  protected readonly gripKeyShortcuts = KC_BAR_GRIP_KEYSHORTCUTS;
  private readonly instance = nextBarInstance++;
  protected readonly rowId = KC_BAR_ROW_ID_PREFIX + this.instance;
  protected readonly gripHintId = KC_BAR_GRIP_HINT_ID_PREFIX + this.instance;
  protected readonly hintId = KC_BAR_SPEECH_HINT_ID_PREFIX + this.instance;
  protected readonly roleStyle = computed(() => kcBarRoleStyle(this.role()));

  private activePointerId: number | null = null;
  private pointerEventsSeen = false;
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  protected readonly docked: boolean;
  /** True while the frame draws this bar; the dock then stays unseen. */
  readonly remoteActive: Signal<boolean>;
  private readonly fieldHints = new KcBarFieldHintWriter();

  constructor() {
    inject(DestroyRef).onDestroy(inject(KcPageHoldService).hold(() => this.busy() || this.awaitingAnswer() || this.handOver.pending()));
    const dock = inject(KC_BAR_DOCK, { optional: true });
    if (dock !== null) inject(DestroyRef).onDestroy(dock.attach(this));
    this.docked = dock !== null;
    this.remoteActive = kcBarRemote({ bar: this, field: () => this.fieldDirective(), microphonePressed: () => this.onMicrophoneClick(), send: () => this.send() });
    afterRenderEffect(() => {
      const hints = this.content().field;
      const field = this.fieldDirective();
      if (field !== undefined) untracked(() => this.fieldHints.apply(this.rowElement().querySelector('.kc-bar-field'), hints));
    });
    effect(() => {
      if (!this.showGrip()) {
        this.activePointerId = null;
      }
    });
    effect((onCleanup) => {
      const speech = this.speech();
      if (speech === null) {
        return;
      }
      const subscription = speech.transcripts.subscribe((recognised) =>
        this.dictated.emit({ text: recognised.text, origin: dictationOrigin(recognised), beforeCleanup: recognised.beforeCleanup }),
      );
      onCleanup(() => subscription.unsubscribe());
    });
    effect((onCleanup) => {
      const speech = this.speech();
      const locked = this.microphoneLocked();
      if (speech === null) {
        return;
      }
      untracked(() => speech.lockMicrophone(locked));
      onCleanup(() => untracked(() => speech.lockMicrophone(false)));
    });
    effect(() => {
      const speech = this.speech();
      const offered = speech !== null && speech.talkModeOffered && speech.available() && !speech.localUnreachable();
      const state = offered ? speech.talkMode() : null;
      untracked(() => this.microphoneFollow.report(state));
    });
    effect(() => {
      const speech = this.speech();
      const on = this.microphoneFollow.pending();
      if (speech === null || on === null || (on && (this.microphoneLocked() || this.awaitingAnswer()))) return;
      if (!speech.available() || speech.localUnreachable() || speech.phase() !== KC_BAR_PHASE_IDLE) return;
      untracked(() => {
        if (this.microphoneFollow.claim() && speech.follow(on)) this.microphonePressed.emit();
      });
    });
    effect((onCleanup) => {
      const speech = this.speech();
      const field = this.fieldDirective();
      if (speech === null || field === undefined) {
        return;
      }
      const subscriptions = [
        outputToObservable(field.talkStart).subscribe(() => speech.talk()),
        outputToObservable(field.talkEnd).subscribe(() => speech.endTalk()),
        outputToObservable(field.talkCancel).subscribe(() => speech.cancel()),
      ];
      onCleanup(() => subscriptions.forEach((subscription) => subscription.unsubscribe()));
    });
    effect((onCleanup) => {
      const field = this.fieldDirective();
      if (field === undefined) {
        return;
      }
      const subscription = outputToObservable(field.sendRequested).subscribe(() => this.send());
      onCleanup(() => subscription.unsubscribe());
    });
  }

  /** Scrolls the listed items to the newest one, after it has been drawn. */
  revealNewestItem(): void {
    afterNextRender(
      () => {
        const list = this.itemList()?.nativeElement;
        if (list) list.scrollTop = list.scrollHeight;
      },
      { injector: this.injector },
    );
  }

  handOut(): readonly KcBarRun[] {
    return this.fieldDirective()?.takeSubmission() ?? [];
  }

  focusField(): void {
    this.fieldDirective()?.focus();
  }

  awaitEnterRelease(): void {
    this.fieldDirective()?.awaitEnterRelease();
  }

  takeOver(runs: readonly KcBarRun[]): void {
    this.fieldDirective()?.takeOver(runs);
  }

  release(sent: readonly KcBarRun[]): void {
    this.fieldDirective()?.release(sent);
  }

  protected transcriptId(): string | null {
    return this.transcriptDirective()?.elementId ?? null;
  }

  protected send(): void {
    const field = this.fieldDirective();
    if (field === undefined || this.switchByCommand(field) || !this.canSend() || this.busy()) {
      return;
    }
    const runs = field.takeSubmission();
    this.submitted.emit({ runs, text: runs.map((run) => run.text).join('') });
    field.focus();
  }

  protected stop(): void {
    this.stopRequested.emit();
    this.fieldDirective()?.focus();
  }

  protected onMicrophoneClick(): void {
    this.microphoneFollow.drop();
    if (this.microphoneLocked() && this.recording()) {
      this.speech()?.press();
      return;
    }
    if (this.microphoneLocked()) {
      return;
    }
    if (!this.microphoneAvailable()) {
      this.toggleHint();
      return;
    }
    this.speech()?.press();
    this.microphonePressed.emit();
  }

  protected onHintHover(inside: boolean): void {
    this.hintHover.set(inside);
    this.hintDismissed.set(false);
  }

  protected onHintFocus(inside: boolean, event: Event): void {
    const next = (event as FocusEvent).relatedTarget;
    const wrap = (event.currentTarget as HTMLElement | null) ?? null;
    if (!inside && next instanceof Node && wrap?.contains(next)) {
      return;
    }
    this.hintFocus.set(inside);
    this.hintDismissed.set(false);
    if (!inside) {
      this.hintPinned.set(false);
    }
  }

  protected onDocumentClick(event: MouseEvent): void {
    const target = event.target;
    if (target instanceof Node && this.host.querySelector('.kc-bar-microphone-wrap')?.contains(target)) {
      return;
    }
    this.hintPinned.set(false);
  }

  protected onHintEscape(event: Event): void {
    if (!this.hintOpen()) {
      return;
    }
    event.stopPropagation();
    this.hintDismissed.set(true);
    this.hintPinned.set(false);
  }

  protected onGripMouseDown(event: MouseEvent): void {
    if (!this.pointerEventsSeen && event.button === KC_BAR_PRIMARY_BUTTON) {
      this.moveStarted.emit({ clientX: event.clientX, clientY: event.clientY });
    }
  }

  protected onGripPointerDown(event: PointerEvent): void {
    this.pointerEventsSeen = true;
    if (event.button !== KC_BAR_PRIMARY_BUTTON) {
      return;
    }
    if (this.activePointerId !== null && this.activePointerId !== event.pointerId) {
      return;
    }
    this.activePointerId = event.pointerId;
    this.capturePointer(event.pointerId);
    this.moveStarted.emit({ clientX: event.clientX, clientY: event.clientY });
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
    if (event.altKey || event.ctrlKey || event.metaKey) {
      return;
    }
    const move = this.moveOf(event.key);
    if (move !== null) {
      event.preventDefault();
      this.movedBy.emit(move);
    } else if (event.key === KcBarGripKey.HOME) {
      event.preventDefault();
      this.moveHomeRequested.emit();
      this.moveReset.emit();
    }
  }

  protected onGripDoubleClick(): void {
    this.moveResetRequested.emit();
    this.moveReset.emit();
  }

  protected onDocumentKeyDown(event: KeyboardEvent): void {
    if (event.key !== KC_BAR_ESCAPE_KEY || isCompositionKey(event)) {
      return;
    }
    const inside = event.target instanceof Node && this.host.contains(event.target);
    if (this.escapeScope() !== KcBarEscapeScope.DOCUMENT && !inside) {
      return;
    }
    const speech = this.speech();
    if (speech !== null && speech.phase() !== KC_BAR_PHASE_IDLE) {
      speech.cancel();
      return;
    }
    this.escaped.emit();
  }

  private switchByCommand(field: KcBarFieldDirective): boolean {
    const switchable = this.handOver.switchableRoles();
    if (switchable.length === 0 || this.handOver.pending()) {
      return false;
    }
    const runs = field.takeSubmission();
    if (runs.some((run) => run.origin === KcBarOrigin.FOREIGN)) {
      return false;
    }
    const apps = (this.bridge.roles() ?? []).flatMap(({ role, name }) => (isKcShellAppRole(role) && switchable.includes(role) ? [{ role, name }] : []));
    const target = kcSwitchCommandTarget(runs.map((run) => run.text).join(''), apps, this.awaitingAnswer());
    if (target === null || target === this.bridge.self()) {
      return false;
    }
    field.release(runs);
    this.handOver.switchTo(target);
    return true;
  }

  private toggleHint(): void {
    if (this.hintOpen()) {
      this.hintDismissed.set(true);
      this.hintPinned.set(false);
    } else {
      this.hintDismissed.set(false);
      this.hintPinned.set(true);
    }
  }

  private capturePointer(pointerId: number): void {
    try {
      this.gripRef()?.nativeElement.setPointerCapture(pointerId);
    } catch {
      return;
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
