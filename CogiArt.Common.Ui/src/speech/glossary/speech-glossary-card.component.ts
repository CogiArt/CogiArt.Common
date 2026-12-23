// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Namensliste" of the section "Sprache" of the settings page: names that the app writes correctly after the speech recognition
 * (a mishearing is replaced by its name, only as a whole word). It shows the built-in names read only in one muted line and lists the
 * own entries (the name in bold, its mishearings muted and comma-separated) with icon commands to change or delete an entry; the
 * plus in the head adds one. Adding and changing happen in place in a small editor with the fields "Name" and "Verhörer" (a
 * comma-separated text, split and trimmed before sending) and icon commands to save or cancel; Enter saves and Escape cancels.
 * There is no form and no save button: every write goes out at once, one at a time. A refusal shows its text at the field the API
 * names, or for the whole card (the list is full, the entry no longer exists, the app does not answer); a success closes the
 * editor and shows the app's confirmation (KC_NOTIFIER success, if the app offers one). A delete needs no confirmation: the entry is quickly added again. The card provides the page service.
 * @param adding - The editor of a new entry is open
 * @param editingId - The id of the own entry whose editor is open; null when none is
 * @param draftTerm - The text of the field "Name"
 * @param draftMishearings - The text of the field "Verhörer"
 * @param busy - A write is running
 * @param termErrorKey - i18n key of the refusal of the name; null when there is none
 * @param mishearingsErrorKey - i18n key of the refusal of the mishearings; null when there is none
 * @param errorKey - i18n key of a refusal that concerns the whole card; null when there is none
 */
import {
  afterNextRender,
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  ElementRef,
  inject,
  Injector,
  OnInit,
  signal,
  viewChild,
} from '@angular/core';
import { focusAfterRender } from '../../core/focus/kc-focus-after-render.helper';
import { focusCardHeading } from '../../core/focus/kc-focus-card-heading.helper';
import { KcRefuseHeldKeyDirective } from '../../core/refuse-held-key/kc-refuse-held-key.directive';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NgTemplateOutlet } from '@angular/common';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { finalize, Observable } from 'rxjs';
import { SpeechGlossaryPageService } from './speech-glossary-page.service';
import { COMMON_SAVED_KEY, KC_NOTIFIER, KcIconCommandDirective, KcLinkedSourceLinkComponent, kcOnLinkedRefresh } from '../../core';
import { KcExplanationComponent } from '../../core/explanation';
import { SpeechGlossaryErrorKeys } from '../shared/speech-glossary-error-keys.constants';
import { SPEECH_GLOSSARY_LIST_SEPARATOR, SpeechGlossaryLimits } from '../shared/speech-glossary.constants';
import { joinMishearings, splitMishearings } from '../shared/speech-glossary-mishearings.helper';
import { SpeechGlossaryEntry } from '../shared/speech-glossary-entry.interface';
import { SpeechGlossaryWriteResult } from '../shared/speech-glossary-write-result.interface';
import { SPEECH_GLOSSARY_ICONS } from './speech-glossary-icons.constants';
import { kcReportUnsavedInput } from '../../core/unsaved-input/kc-report-unsaved-input.helper';

const DELETED_KEY = 'settings.speech.glossary.deleted';

@Component({
  selector: 'kc-speech-glossary-card',
  hostDirectives: [KcRefuseHeldKeyDirective],
  imports: [TranslateModule, FaIconComponent, KcIconCommandDirective, KcExplanationComponent, KcLinkedSourceLinkComponent, NgTemplateOutlet],
  providers: [SpeechGlossaryPageService],
  templateUrl: './speech-glossary-card.component.html',
  styleUrl: './speech-glossary-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SpeechGlossaryCardComponent implements OnInit {
  protected readonly page = inject(SpeechGlossaryPageService);
  private readonly notifier = inject(KC_NOTIFIER);
  private readonly destroyRef = inject(DestroyRef);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;

  protected readonly icons = SPEECH_GLOSSARY_ICONS;
  protected readonly textMaxLength = SpeechGlossaryLimits.TEXT_MAX_LENGTH;

  protected readonly adding = signal(false);
  protected readonly editingId = signal<string | null>(null);
  protected readonly draftTerm = signal('');
  protected readonly draftMishearings = signal('');
  protected readonly busy = signal(false);
  protected readonly termErrorKey = signal<string | null>(null);
  protected readonly mishearingsErrorKey = signal<string | null>(null);
  protected readonly errorKey = signal<string | null>(null);

  protected readonly editorOpen = computed(() => this.adding() || this.editingId() !== null);
  protected readonly builtInParams = computed(() => {
    const terms = (this.page.glossary()?.builtIn ?? []).map((entry) => entry.term);
    return terms.length === 0 ? null : { terms: terms.join(SPEECH_GLOSSARY_LIST_SEPARATOR) };
  });

  private readonly termInput = viewChild<ElementRef<HTMLInputElement>>('termInput');

  constructor() {
    kcReportUnsavedInput({ input: () => this.editorChanged() });
    kcOnLinkedRefresh(() => this.page.load());
  }

  ngOnInit(): void {
    this.page.load();
  }

  private editorChanged(): boolean {
    if (!this.editorOpen()) return false;
    const stored = this.page.glossary()?.own.find((entry) => entry.id === this.editingId());
    const mishearings = stored === undefined ? '' : joinMishearings(stored.mishearings);
    return this.draftTerm() !== (stored?.term ?? '') || this.draftMishearings() !== mishearings;
  }

  protected mishearingsOf(entry: { readonly mishearings: readonly string[] }): string {
    return joinMishearings(entry.mishearings);
  }

  protected startAdd(): void {
    if (this.busy()) return;
    this.open(null, '', '');
  }

  protected startEdit(entry: SpeechGlossaryEntry): void {
    if (this.busy()) return;
    this.open(entry.id, entry.term, joinMishearings(entry.mishearings));
  }

  protected cancel(): void {
    if (this.busy()) return;
    this.close();
  }

  protected save(): void {
    if (this.busy() || !this.editorOpen()) return;
    const term = this.draftTerm().trim();
    this.clearErrors();
    if (term === '') {
      this.termErrorKey.set(SpeechGlossaryErrorKeys.TERM_MISSING);
      return;
    }
    const request = { term, mishearings: splitMishearings(this.draftMishearings()) };
    const id = this.editingId();
    this.send(id === null ? this.page.add(request) : this.page.update(id, request), COMMON_SAVED_KEY, true);
  }

  protected remove(entry: SpeechGlossaryEntry): void {
    if (this.busy()) return;
    this.clearErrors();
    focusCardHeading(this.host);
    this.send(this.page.remove(entry.id), DELETED_KEY, false);
  }

  private send(write: Observable<SpeechGlossaryWriteResult>, doneKey: string, closeEditor: boolean): void {
    this.busy.set(true);
    write
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        if (result.sessionEnded || result.handledByApp === true) return;
        this.termErrorKey.set(result.termErrorKey);
        this.mishearingsErrorKey.set(result.mishearingsErrorKey);
        this.errorKey.set(result.errorKey);
        const refused = result.termErrorKey !== null || result.mishearingsErrorKey !== null || result.errorKey !== null;
        if (closeEditor && (!refused || result.errorKey === SpeechGlossaryErrorKeys.NOT_FOUND)) this.close(false);
        if (!refused) this.notifier.success?.(doneKey);
      });
  }

  private open(id: string | null, term: string, mishearings: string): void {
    this.adding.set(id === null);
    this.editingId.set(id);
    this.draftTerm.set(term);
    this.draftMishearings.set(mishearings);
    this.clearErrors();
    afterNextRender(() => this.termInput()?.nativeElement.focus(), { injector: this.injector });
  }

  private close(clear = true): void {
    const id = this.editingId();
    focusAfterRender(this.injector, this.host, id === null ? '#kc-glossary-add' : `[data-entry="${id}"] .entry-edit`);
    this.adding.set(false);
    this.editingId.set(null);
    this.draftTerm.set('');
    this.draftMishearings.set('');
    if (clear) this.clearErrors();
  }

  private clearErrors(): void {
    this.termErrorKey.set(null);
    this.mishearingsErrorKey.set(null);
    this.errorKey.set(null);
  }
}
