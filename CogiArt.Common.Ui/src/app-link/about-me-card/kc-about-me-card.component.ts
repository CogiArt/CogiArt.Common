// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The owner's own details for all apps, on the profile page of the house: every entry optional, each changeable and deletable on its
 * own, and everything at once after a question. Only changed entries are sent, and what is typed while they are on their way stays as
 * not saved; after a save that broke off, what was stored is not
 * sent again and the rest stays typed. Shows nothing where the server knows no details.
 * A kind the server names no app for is left out unless something is stored in it. A box at the top says what a suggestion filled
 * and offers to save it there. What the person has already clicked to save (suggestion.save) is saved at once into the empty fields,
 * after another look at what is stored; the box then names what the server confirmed and can undo exactly that,
 * until more of the suggestion is saved.
 * The fields stand on three tabs with one save and one undo for all of them; what is typed stays on a change of tab. A tab with
 * something unsaved, suggested or refused carries a sign, and a save that fails at a field opens its tab and leads there.
 * @param notes - Translation keys of the app's own notes under the general one, for what only the app knows
 * @param suggestion - Fills only fields that are empty in the store and untouched, marked as not saved; without its save mark it is never saved by itself.
 * For hobbies and interests it stands in the open row while no row of the kind is or was stored under this suggestion
 * @param suggestionUsed - The suggestion is spent, after a save or after everything was deleted
 */
import { HttpErrorResponse } from '@angular/common/http';
import { afterNextRender, ChangeDetectionStrategy, Component, computed, DestroyRef, effect, ElementRef, inject, Injector, input, linkedSignal, OnInit, output, signal, untracked, viewChildren, WritableSignal } from '@angular/core';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { concatMap, finalize, from, map, Observable, of, switchMap, tap, toArray } from 'rxjs';
import { KcTimestampPipe, LoadedResource } from '../../core';
import type { KcAboutMeSuggestion } from '../../frame/outside/kc-about-me-suggestion.interface';
import { KcExplanationComponent } from '../../core/explanation/kc-explanation.component';
import { KC_CONFIRM_DIALOG_TITLE_ID, KC_DIALOG_OPENER, KcConfirmDialogComponent } from '../../core/dialog';
import { kcReportUnsavedInput } from '../../core/unsaved-input/kc-report-unsaved-input.helper';
import { focusCardHeading } from '../../core/focus/kc-focus-card-heading.helper';
import { KcRefuseHeldKeyDirective } from '../../core/refuse-held-key/kc-refuse-held-key.directive';
import { LanguageService } from '../../language';
import { AboutMe } from '../shared/about-me.interface';
import { DataAboutMeService } from '../shared/data-about-me.service';
import { AboutMeKind } from '../shared/about-me-kind.interface';
import { AboutMeEntry } from '../shared/about-me-entry.interface';
import { AboutMeBlock } from './kc-about-me-block.interface';
import { AboutMeChange } from './kc-about-me-change.interface';
import { ABOUT_ME_LOOKS, ABOUT_ME_MAX_HOBBY_ROWS, ABOUT_ME_MAX_LABEL_LENGTH, ABOUT_ME_MAX_ROWS, ABOUT_ME_SUGGESTED_ROW_KINDS, ABOUT_ME_TAB_SIGNS, ABOUT_ME_TABS, HOBBY_KIND, isAddressPart } from './kc-about-me-card.constants';
import { AboutMeGroup } from './kc-about-me-group.interface';
import { AboutMeLine } from './kc-about-me-line.interface';
import { AboutMeTab } from './kc-about-me-tab.type';
import { AboutMeTabView } from './kc-about-me-tab-view.interface';

const FAMILY_KINDS: readonly string[] = ['birthYear', 'maritalStatus', 'child'];
const SAVE_FAILED_KEY = 'app-link.about-me.save-failed';
const SAVE_UNREACHABLE_KEY = 'app-link.about-me.save-unreachable';
const REFUSED_VALUE_STATUS = 400;
const STREET_KIND = 'street';
const COUNTRY_KIND = 'country';
/** The suggestions whose click was followed, for every card: another card that gets the same one saves nothing. */
const FOLLOWED_CLICKS = new WeakSet<KcAboutMeSuggestion>();
const DELETE_FAILED_KEY = 'app-link.about-me.delete-failed';
const DELETE_DIALOG = {
  titleKey: 'app-link.about-me.delete-all-title',
  messageKey: 'app-link.about-me.delete-all-message',
  confirmKey: 'app-link.about-me.delete-all',
};

@Component({
  selector: 'kc-about-me-card',
  host: { 'data-kc-shown': 'conduct/about-me' },
  hostDirectives: [KcRefuseHeldKeyDirective],
  imports: [TranslateModule, KcTimestampPipe, KcExplanationComponent],
  templateUrl: './kc-about-me-card.component.html',
  styleUrl: './kc-about-me-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcAboutMeCardComponent implements OnInit {
  private readonly focusRoot = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private readonly api = inject(DataAboutMeService);
  private readonly dialogs = inject(KC_DIALOG_OPENER);
  private readonly injector = inject(Injector);
  private readonly destroyRef = inject(DestroyRef);
  private readonly translate = inject(TranslateService);

  readonly notes = input<readonly string[]>([]);
  readonly suggestion = input<KcAboutMeSuggestion | null>(null);
  readonly suggestionUsed = output<void>();
  private readonly offered = linkedSignal(() => this.suggestion());
  protected readonly gone = computed(() => this.offered()?.gone === true);

  private readonly details = new LoadedResource<AboutMe | null>(() => this.api.read(), null, this.destroyRef);
  protected readonly loaded = this.details.value;
  protected readonly busy = signal(false);
  protected readonly errorKey = signal<string | null>(null);
  private readonly typed = signal<Readonly<Record<string, string>>>({});
  private readonly typedLabels = signal<Readonly<Record<string, string>>>({});
  /** Inputs that are stored but not yet read back: they stay on screen and are not sent again. */
  private readonly unshown = signal<readonly string[]>([]);
  protected readonly tabSigns = ABOUT_ME_TAB_SIGNS;
  protected readonly maxLabelLength = ABOUT_ME_MAX_LABEL_LENGTH;
  protected readonly language = inject(LanguageService).language;

  /** What was saved on the click that brought the suggestion, as the server confirmed it. */
  private readonly savedAtOnce = signal<readonly AboutMeEntry[]>([]);
  protected readonly savedLabelKeys = computed(() => {
    const keys = this.savedAtOnce().map((entry) => entry.key);
    return ABOUT_ME_LOOKS.filter((look) => keys.includes(look.key)).map((look) => look.labelKey);
  });
  protected readonly undone = signal(false);
  /** The address of the conversation is left out, because other details of an address stand here: no part of it reaches a field. */
  protected readonly addressHeld = signal(false);
  /** The conversation names a street the app could not read for sure, and the rest of the address came along. */
  private readonly streetUnclear = signal(false);
  protected readonly streetMissing = computed(
    () => this.streetUnclear() && !this.addressHeld() && this.blocks().some((block) => block.key === STREET_KIND && block.lines[0].value === ''),
  );
  /** The suggestion already looked at: each is saved by itself at most once. */
  private followed: KcAboutMeSuggestion | null = null;
  /** New rows that were stored while the person went on typing in them, until they are read back with their id. */
  private continued: readonly { readonly entry: AboutMeEntry; readonly known: readonly string[] }[] = [];
  /** A save asked for while new rows are not read back yet: it waits for their ids. */
  private saveWaits = false;

  /** The kinds that held a row while this suggestion was offered: removing the row does not bring the suggestion back. */
  private readonly held = linkedSignal<{ offered: KcAboutMeSuggestion | null; kinds: readonly AboutMeKind[] }, ReadonlySet<string>>({
    source: () => ({ offered: this.offered(), kinds: this.loaded()?.kinds ?? [] }),
    computation: ({ offered, kinds }, previous) =>
      new Set([
        ...(previous?.source.offered === offered ? previous.value : []),
        ...kinds.filter((kind) => kind.rows.length > 0).map((kind) => kind.key),
      ]),
  });

  private readonly blocks = computed<readonly AboutMeBlock[]>(() => {
    const kinds = new Map((this.loaded()?.kinds ?? []).map((kind) => [kind.key, kind]));
    return ABOUT_ME_LOOKS.flatMap((look) => {
      const kind = kinds.get(look.key);
      const unlinked = this.loaded()?.unlinked ?? [];
      const receiving = [...new Set([...(kind?.recipients ?? []), ...(kind?.maskRecipients ?? [])])];
      const later = receiving.filter((name) => unlinked.includes(name));
      const shown = kind && (receiving.length > 0 || kind.rows.length > 0);
      return shown ? [{ ...kind, ...look, later, lines: this.linesOf(kind) }] : [];
    });
  });

  /** The input whose value the last save could not store; counts only while its error is shown. */
  private readonly failedSlot = signal<string | null>(null);
  protected readonly failed = computed(() => (this.errorKey() === null ? null : this.failedSlot()));
  private readonly chosenTab = signal<AboutMeTab>('person');
  private readonly tabButtons = viewChildren<ElementRef<HTMLButtonElement>>('tabButton');

  /** The tabs that have a field to show. */
  protected readonly tabs = computed<readonly AboutMeTabView[]>(() =>
    ABOUT_ME_TABS.flatMap((id) => {
      const blocks = this.blocks().filter((block) => block.tab === id);
      return blocks.length > 0 ? [{ id, labelKey: 'app-link.about-me.tab.' + id, mark: this.markOf(blocks), groups: this.groupsOf(blocks) }] : [];
    }),
  );
  protected readonly tab = computed(() => this.tabs().find(({ id }) => id === this.chosenTab())?.id ?? this.tabs()[0]?.id);

  private groupsOf(blocks: readonly AboutMeBlock[]): readonly AboutMeGroup[] {
    return blocks.reduce<AboutMeGroup[]>((groups, block) => {
      const titleKey = block.groupKey ?? null;
      const last = groups.at(-1);
      if (titleKey !== null && last?.titleKey === titleKey) {
        return [...groups.slice(0, -1), { ...last, blocks: [...last.blocks, block] }];
      }
      return [...groups, { id: block.key, titleKey, blocks: [block] }];
    }, []);
  }

  /** The labels of the fields that show a suggestion nobody has stored or typed yet. */
  private readonly takenKeys = computed(() =>
    this.blocks()
      .filter((block) => block.lines.some((line) => line.suggested))
      .map((block) => block.labelKey),
  );

  /** A suggestion once filled a field, so typing over all of them does not turn it into one that brought nothing. */
  private readonly filled = linkedSignal<{ offered: KcAboutMeSuggestion | null; now: boolean }, boolean>({
    source: () => ({ offered: this.offered(), now: this.takenKeys().length > 0 }),
    computation: ({ offered, now }, previous) => now || (previous?.source.offered === offered && previous.value),
  });

  protected readonly notice = computed<{ readonly textKey: string; readonly labelKeys: readonly string[] } | null>(() => {
    if (this.offered() === null || this.gone()) return null;
    const labelKeys = this.takenKeys();
    const filled = this.filled() || this.savedAtOnce().length > 0;
    if (labelKeys.length > 0) return { textKey: 'app-link.about-me.suggestion-taken', labelKeys };
    return filled || this.addressHeld() ? null : { textKey: 'app-link.about-me.suggestion-nothing', labelKeys };
  });

  protected readonly boxClass = computed(() => {
    if (this.notice() || this.addressHeld()) return 'alert alert-warning suggestion-box';
    return this.savedLabelKeys().length > 0 || this.undone() ? 'alert alert-success suggestion-box' : '';
  });

  protected readonly fromConversation = computed(() => this.savedLabelKeys().length > 0 || this.takenKeys().length > 0);

  /** Every app shown somewhere on the card that has no connection noted for it, once. */
  protected readonly later = computed(() => [...new Set(this.blocks().flatMap((block) => block.later))]);

  /** True while the server knows the family details and names no app for any of them. */
  protected readonly familyHeldBack = computed(() => {
    const family = (this.loaded()?.kinds ?? []).filter((kind) => FAMILY_KINDS.includes(kind.key));
    return family.length > 0 && family.every((kind) => kind.recipients.length === 0);
  });

  protected readonly postalCodeShown = computed(() => this.blocks().some((block) => block.key === 'postalCode'));

  private readonly changes = computed<readonly AboutMeChange[]>(() =>
    this.blocks().flatMap((block) =>
      block.lines.flatMap((line) => {
        if (this.unshown().includes(line.slot)) return [];
        const stored = block.rows.find((row) => (block.multiple ? row.id === line.id : true));
        const value = stored?.value ?? '';
        const label = stored?.label ?? '';
        const isNew = block.multiple && line.id === null;
        const unchanged = isNew ? line.value === '' : line.value === value && line.label === label;
        if (unchanged) return [];
        const entry: AboutMeEntry = {
          key: block.key,
          value: line.value,
          ...(line.id === null ? {} : { id: line.id }),
          ...(block.labelled ? { label: line.label } : {}),
        };
        return [{ slot: line.slot, entry, suggested: line.suggested }];
      }),
    ),
  );

  protected readonly changed = computed(() => this.changes().length > 0);
  protected readonly anything = computed(() => (this.loaded()?.kinds ?? []).some((kind) => kind.rows.length > 0));

  constructor() {
    // A suggestion alone is nothing the person would lose: it is forgotten on leaving.
    kcReportUnsavedInput({ input: () => this.changes().some((change) => !change.suggested) });
    effect(() => {
      this.loaded();
      untracked(() => {
        this.moveContinued();
        this.forget(this.unshown());
        this.unshown.set([]);
      });
    });
    effect(() => {
      if (!this.details.loading()) untracked(() => this.saveWaiting());
    });
    effect(() => {
      const suggestion = this.offered();
      if (suggestion === null || suggestion === this.followed || this.loaded() === null || this.busy()) return;
      this.followed = suggestion;
      untracked(() => {
        this.undone.set(false);
        this.streetUnclear.set(suggestion.streetUnclear === true && !!(suggestion.postalCode || suggestion.homeTown));
        if (suggestion.save !== true) {
          const kinds = this.loaded()?.kinds ?? [];
          this.addressHeld.set(this.addressWaits(suggestion, kinds) && this.leavesAddressOut(suggestion, kinds));
          return this.savedAtOnce.set([]);
        }
        if (FOLLOWED_CLICKS.has(suggestion)) return this.offered.set(null);
        FOLLOWED_CLICKS.add(suggestion);
        this.saveAtOnce(suggestion);
      });
    });
  }

  ngOnInit(): void {
    this.details.load();
  }

  protected choose(tab: AboutMeTab): void {
    this.chosenTab.set(tab);
  }

  /** Arrow keys go round the tabs, Home and End to the first and the last. */
  protected moveTab(event: KeyboardEvent, index: number): void {
    if (event.ctrlKey || event.altKey || event.metaKey || event.shiftKey) return;
    const count = this.tabs().length;
    const target = { ArrowRight: (index + 1) % count, ArrowLeft: (index - 1 + count) % count, Home: 0, End: count - 1 }[event.key];
    if (target === undefined) return;
    event.preventDefault();
    this.choose(this.tabs()[target].id);
    this.tabButtons()[target].nativeElement.focus();
  }

  /** The names as one list in the language of the page. */
  protected apps(names: readonly string[]): string {
    return new Intl.ListFormat(this.language(), { type: 'conjunction' }).format(names);
  }

  protected names(labelKeys: readonly string[]): string {
    return labelKeys.map((key) => this.translate.instant(key) as string).join(', ');
  }

  /** The button of the box is gone after a save, so the focus moves to the heading first. */
  protected saveFromNotice(): void {
    focusCardHeading(this.focusRoot);
    this.save();
  }

  protected codeBesideTown(group: AboutMeGroup): boolean {
    return ['postalCode', 'homeTown'].every((key) => group.blocks.some((block) => block.key === key));
  }

  protected type(slot: string, event: Event): void {
    this.keep(this.typed, slot, event);
  }

  protected typeLabel(slot: string, event: Event): void {
    this.keep(this.typedLabels, slot, event);
  }

  protected save(): void {
    if (this.busy() || !this.changed()) return;
    if (this.rowMissing()) {
      this.saveWaits = true;
      if (!this.details.loading()) this.details.load();
      return;
    }
    this.begin();
    const stored: string[] = [];
    let changes = this.changes();
    let leftOut = false;
    let saving: string | undefined;
    const sent = { typed: this.typed(), labels: this.typedLabels() };
    this.withoutMixedAddress(changes)
      .pipe(
        switchMap((left) => {
          leftOut = left.length < changes.length;
          if (leftOut) this.addressHeld.set(true);
          changes = left;
          return from(left);
        }),
        concatMap(({ slot, entry }) => {
          saving = slot;
          return this.api.save(entry).pipe(tap({ complete: () => stored.push(slot) }));
        }),
        toArray(),
        finalize(() => this.busy.set(false)),
      )
      .subscribe({
        next: () => {
          this.dropPartialUndo(changes);
          this.spendSuggestion();
          this.addressHeld.set(leftOut);
          this.noteContinued(changes.map(({ entry }) => entry));
          this.unshown.set(this.untouchedSince(sent, [...Object.keys(sent.typed), ...Object.keys(sent.labels)]));
          this.details.load();
        },
        error: (error: unknown) => {
          this.errorKey.set(this.saveErrorKey(error));
          this.leadTo(saving);
          if (stored.length === 0) return;
          this.dropPartialUndo(changes.slice(0, stored.length));
          this.noteContinued(changes.slice(0, stored.length).map(({ entry }) => entry));
          this.unshown.set(this.untouchedSince(sent, stored));
          this.details.load();
        },
      });
  }

  /** Once more of the suggestion is stored than the click saved, the undo would take back only a part of it. */
  private dropPartialUndo(stored: readonly AboutMeChange[]): void {
    if (stored.some(({ suggested }) => suggested)) this.savedAtOnce.set([]);
  }

  /** Deletes what was saved at once, as far as it still stands there unchanged, and takes the suggestion away with it. */
  protected undo(): void {
    if (this.busy()) return;
    this.begin();
    focusCardHeading(this.focusRoot);
    this.api
      .read()
      .pipe(
        switchMap(({ kinds }) => from(this.stillStanding(kinds))),
        concatMap((entry) => this.api.save(entry)),
        toArray(),
        finalize(() => this.busy.set(false)),
      )
      .subscribe({
        next: () => {
          this.savedAtOnce.set([]);
          this.undone.set(true);
          this.spendSuggestion();
          this.details.load();
        },
        error: () => {
          this.errorKey.set(DELETE_FAILED_KEY);
          this.details.load();
        },
      });
  }

  /** Deletes one row of a kind with several; what is typed elsewhere stays. */
  protected remove(key: string, line: AboutMeLine): void {
    if (this.busy() || line.id === null) return;
    this.begin();
    focusCardHeading(this.focusRoot);
    this.api
      .save({ key, id: line.id, value: '' })
      .pipe(finalize(() => this.busy.set(false)))
      .subscribe({
        next: () => {
          this.forget([line.slot]);
          this.details.load();
        },
        error: () => this.errorKey.set(DELETE_FAILED_KEY),
      });
  }

  protected deleteAll(): void {
    if (this.busy()) return;
    this.begin();
    const dialog = this.dialogs.open(KcConfirmDialogComponent, {
      injector: this.injector,
      titleId: KC_CONFIRM_DIALOG_TITLE_ID,
      configure: (confirm) => confirm.configure({ ...DELETE_DIALOG, messageParams: {} }),
    });
    dialog.result.then(
      () => {
        focusCardHeading(this.focusRoot);
        this.api
          .deleteAll()
          .pipe(finalize(() => this.busy.set(false)))
          .subscribe({
            next: () => {
              this.savedAtOnce.set([]);
              this.spendSuggestion();
              this.reload();
            },
            error: () => this.errorKey.set(DELETE_FAILED_KEY),
          });
      },
      () => this.busy.set(false),
    );
  }

  private begin(): void {
    this.busy.set(true);
    this.errorKey.set(null);
    this.failedSlot.set(null);
  }

  /** Opens the tab of the input that could not be stored and puts the focus there. */
  private leadTo(slot: string | undefined): void {
    const block = this.blocks().find(({ lines }) => lines.some((line) => line.slot === slot));
    const line = block?.lines.find((each) => each.slot === slot);
    if (!block || !line) return;
    this.failedSlot.set(line.slot);
    this.chosenTab.set(block.tab);
    afterNextRender(() => this.focusRoot.querySelector<HTMLElement>('#' + line.domId)?.focus(), { injector: this.injector });
  }

  private markOf(blocks: readonly AboutMeBlock[]): AboutMeTabView['mark'] {
    const slots = blocks.flatMap((block) => block.lines.map((line) => line.slot));
    const own = this.changes().filter((change) => slots.includes(change.slot));
    if (slots.some((slot) => slot === this.failed())) return 'failed';
    if (own.some((change) => !change.suggested)) return 'unsaved';
    return own.length > 0 ? 'suggested' : null;
  }

  /**
   * A suggested address is looked at again before it is saved: beside a part that was stored elsewhere since, it would become a mixture. It is
   * compared with the whole suggestion, because what is still offered no longer names the parts that were saved on the click.
   */
  private withoutMixedAddress(changes: readonly AboutMeChange[]): Observable<readonly AboutMeChange[]> {
    const suggestedPart = ({ suggested, entry }: AboutMeChange): boolean => suggested && isAddressPart(entry.key);
    if (!changes.some(suggestedPart)) return of(changes);
    const typed = this.typed();
    const whole = this.suggestion() as Readonly<Record<string, unknown>> | null;
    return this.api.read().pipe(
      map(({ kinds }) => {
        const mixed = kinds.some((kind) => {
          if (!isAddressPart(kind.key) || typed[kind.key] !== undefined) return false;
          return this.standsAgainst(kind.key, kind.rows[0]?.value ?? '', String(whole?.[kind.key] ?? ''));
        });
        return mixed ? changes.filter((change) => !suggestedPart(change)) : changes;
      }),
    );
  }

  private saveAtOnce(suggestion: KcAboutMeSuggestion): void {
    this.begin();
    const stored: AboutMeEntry[] = [];
    let open: readonly AboutMeEntry[] = [];
    let saving: string | undefined;
    let standing: ReadonlySet<string> = new Set();
    const show = (): void => {
      const left = open.filter((entry) => !stored.includes(entry));
      if (stored.length > 0) this.savedAtOnce.set(stored);
      if (this.offered() === suggestion) {
        this.leaveOffered(suggestion, left);
        this.held.set(standing);
      }
      // What the person typed into such a field meanwhile stays, as not saved.
      const untouched = stored.filter((entry) => this.typed()[entry.key] === undefined);
      this.noteContinued(stored);
      this.typed.update((typed) => ({ ...typed, ...Object.fromEntries(untouched.map((entry) => [entry.key, entry.value])) }));
      this.unshown.set(untouched.map((entry) => entry.key));
      this.details.load();
    };
    this.api
      .read()
      .pipe(
        switchMap(({ kinds }) => {
          const addressWaits = this.addressWaits(suggestion, kinds);
          this.addressHeld.set(addressWaits && this.leavesAddressOut(suggestion, kinds));
          // A row that was deleted elsewhere since the card was opened no longer stands in the way.
          standing = new Set(kinds.filter((kind) => kind.rows.length > 0).map((kind) => kind.key));
          this.held.set(standing);
          open = this.openTo(kinds);
          return from(open.filter((entry) => !addressWaits || !isAddressPart(entry.key)));
        }),
        concatMap((entry) => {
          saving = entry.key;
          return this.api.save(entry).pipe(tap({ complete: () => stored.push(entry) }));
        }),
        toArray(),
        finalize(() => this.busy.set(false)),
      )
      .subscribe({
        next: show,
        error: (error: unknown) => {
          this.errorKey.set(this.saveErrorKey(error));
          this.leadTo(saving);
          if (stored.length > 0) show();
        },
      });
  }

  /** What the click did not save stays as an ordinary suggestion; nothing of it is left once all is saved. */
  private leaveOffered(suggestion: KcAboutMeSuggestion, left: readonly AboutMeEntry[]): void {
    const rest: KcAboutMeSuggestion | null = left.length > 0 ? Object.fromEntries(left.map(({ key, value }) => [key, value])) : null;
    this.followed = rest ?? (this.savedAtOnce().length > 0 ? null : suggestion);
    this.offered.set(this.followed);
  }

  /** The suggested values for the fields the card shows that are empty in the store and untouched. */
  private openTo(kinds: readonly AboutMeKind[]): readonly AboutMeEntry[] {
    return ABOUT_ME_LOOKS.flatMap(({ key }) => {
      const kind = kinds.find((each) => each.key === key);
      if (!kind || kind.recipients.length === 0 || kind.rows.length > 0 || this.typed()[key] !== undefined) return [];
      const value = this.suggestedFor(kind);
      return value === '' ? [] : [{ key, value }];
    });
  }

  /**
   * Whether the suggested address needs another look: beside a part that is there and not the suggested one, or with a part too long for its
   * field, it would be stored as a mixture. A country alone fits every address that names none.
   */
  private addressWaits(suggestion: KcAboutMeSuggestion, kinds: readonly AboutMeKind[]): boolean {
    return kinds.some((kind) => {
      if (!isAddressPart(kind.key)) return false;
      const said = String((suggestion as Readonly<Record<string, unknown>>)[kind.key] ?? '').trim();
      if (kind.recipients.length > 0 && said.length > kind.maxLength) return true;
      return this.standsAgainst(kind.key, this.typed()[kind.key] ?? kind.rows[0]?.value ?? '', said);
    });
  }

  /** Whether a part that is there is not the suggested one. */
  private standsAgainst(key: string, there: string, suggested: string): boolean {
    const held = there.trim().toLowerCase();
    const said = suggested.trim().toLowerCase();
    return held !== '' && held !== said && !(said === '' && key === COUNTRY_KIND);
  }

  /** Whether the conversation names a part of an address that does not stand here, beside another part that does. */
  private leavesAddressOut(suggestion: KcAboutMeSuggestion, kinds: readonly AboutMeKind[]): boolean {
    const parts = kinds.filter((kind) => isAddressPart(kind.key)).map((kind) => ({
      said: String((suggestion as Readonly<Record<string, unknown>>)[kind.key] ?? '').trim().toLowerCase(),
      held: (this.typed()[kind.key] ?? kind.rows[0]?.value ?? '').trim().toLowerCase(),
    }));
    return parts.some(({ said, held }) => said !== '' && said !== held) && parts.some(({ said, held }) => held !== '' && held !== said);
  }

  private saveErrorKey(error: unknown): string {
    return error instanceof HttpErrorResponse && error.status === REFUSED_VALUE_STATUS ? SAVE_FAILED_KEY : SAVE_UNREACHABLE_KEY;
  }

  /** A row that got a label since is no longer the one that was saved. */
  private stillStanding(kinds: readonly AboutMeKind[]): readonly AboutMeEntry[] {
    return this.savedAtOnce().flatMap(({ key, value, label = '' }) => {
      const kind = kinds.find((each) => each.key === key);
      const row = kind?.rows.find((each) => each.value === value && each.label === label);
      return kind && row ? [{ key, value: '', ...(kind.multiple ? { id: row.id } : {}) }] : [];
    });
  }

  private spendSuggestion(): void {
    this.addressHeld.set(false);
    this.streetUnclear.set(false);
    if (this.suggestion() === null) return;
    this.offered.set(null);
    this.suggestionUsed.emit();
  }

  /** The suggestion for the empty field of a kind, where it fits the field or its choices; else empty. */
  private suggestedFor(kind: AboutMeKind): string {
    if (this.addressHeld() && isAddressPart(kind.key)) return '';
    const closed = kind.multiple && (!ABOUT_ME_SUGGESTED_ROW_KINDS.includes(kind.key) || this.held().has(kind.key));
    const value = closed ? undefined : (this.offered() as Readonly<Record<string, unknown>> | null)?.[kind.key];
    if (typeof value !== 'string' || value === '' || value.length > kind.maxLength) return '';
    const choices = ABOUT_ME_LOOKS.find((look) => look.key === kind.key)?.choices;
    return choices && !choices.some((choice) => choice.value === value) ? '' : value;
  }

  /** Those of the inputs whose text and label are still the ones that were sent. */
  private untouchedSince(sent: { typed: Readonly<Record<string, string>>; labels: Readonly<Record<string, string>> }, slots: readonly string[]): readonly string[] {
    return slots.filter((slot) => this.typed()[slot] === sent.typed[slot] && this.typedLabels()[slot] === sent.labels[slot]);
  }

  private noteContinued(stored: readonly AboutMeEntry[]): void {
    const kinds = this.loaded()?.kinds ?? [];
    this.continued = stored.flatMap((entry) => {
      const kind = kinds.find(({ key, multiple }) => key === entry.key && multiple);
      return kind && entry.id === undefined ? [{ entry, known: kind.rows.map(({ id }) => id) }] : [];
    });
  }

  /** Whether a new row has text that goes on from the stored one, while its id is not known yet. */
  private rowMissing(): boolean {
    return this.continued.some(({ entry: { key } }) => this.typed()[key] !== undefined && !this.unshown().includes(key));
  }

  private saveWaiting(): void {
    if (!this.saveWaits) return;
    this.saveWaits = false;
    if (this.rowMissing()) return this.errorKey.set(SAVE_UNREACHABLE_KEY);
    this.save();
  }

  /** What goes on from a new row that is stored by now belongs to that row, or the next save would store it a second time. Another text stays a new row. */
  private moveContinued(): void {
    const kinds = this.loaded()?.kinds;
    if (!kinds) return;
    for (const { entry, known } of this.continued) {
      const value = entry.value.trim();
      const text = this.typed()[entry.key];
      const label = this.typedLabels()[entry.key];
      const added = kinds.find(({ key }) => key === entry.key)?.rows.filter((each) => !known.includes(each.id)) ?? [];
      // The server may have cleaned the value, so the only new row counts too.
      const row = added.find((each) => each.value === value) ?? (added.length === 1 ? added[0] : undefined);
      if (!row || this.unshown().includes(entry.key) || text === undefined || !text.trimStart().startsWith(value)) continue;
      const slot = `${entry.key}|${row.id}`;
      this.forget([entry.key]);
      this.typed.update((typed) => ({ ...typed, [slot]: text }));
      if (label !== undefined) this.typedLabels.update((labels) => ({ ...labels, [slot]: label }));
      this.moveFocus(entry.key, slot);
    }
    this.continued = [];
  }

  /** The person goes on typing where the text went. */
  private moveFocus(key: string, slot: string): void {
    const from = this.focusRoot.ownerDocument.activeElement;
    const open = 'kc-about-me-' + key;
    const suffix = from?.id === open + '-label' ? '-label' : '';
    if (from?.id !== open + suffix) return;
    const caret = from instanceof HTMLInputElement ? from.selectionStart : null;
    afterNextRender(
      () => {
        const line = this.blocks().flatMap((block) => block.lines).find((each) => each.slot === slot);
        const input = line && this.focusRoot.querySelector<HTMLElement>('#' + line.domId + suffix);
        input?.focus();
        if (input instanceof HTMLInputElement && caret !== null) input.setSelectionRange(caret, caret);
      },
      { injector: this.injector },
    );
  }

  private forget(slots: readonly string[]): void {
    const without = (typed: Readonly<Record<string, string>>) =>
      Object.fromEntries(Object.entries(typed).filter(([slot]) => !slots.includes(slot)));
    this.typed.update(without);
    this.typedLabels.update(without);
  }

  private keep(target: WritableSignal<Readonly<Record<string, string>>>, slot: string, event: Event): void {
    const value = (event.target as HTMLInputElement | HTMLSelectElement | HTMLTextAreaElement).value;
    this.errorKey.set(null);
    this.unshown.update((slots) => slots.filter((each) => each !== slot));
    target.update((typed) => ({ ...typed, [slot]: value }));
  }

  private linesOf(kind: AboutMeKind): readonly AboutMeLine[] {
    const suggestion = this.suggestedFor(kind);
    const line = (slot: string, domId: string, id: string | null, value: string, label: string): AboutMeLine => {
      const proposed = value === '' && this.typed()[slot] === undefined ? suggestion : '';
      return {
        slot,
        domId,
        id,
        value: this.typed()[slot] ?? (proposed || value),
        label: this.typedLabels()[slot] ?? label,
        suggested: proposed !== '' && !this.unshown().includes(slot),
      };
    };
    const domId = 'kc-about-me-' + kind.key;
    if (!kind.multiple) {
      return [line(kind.key, domId, null, kind.rows[0]?.value ?? '', kind.rows[0]?.label ?? '')];
    }
    const kept = kind.rows.map((row, index) => line(`${kind.key}|${row.id}`, `${domId}-${index}`, row.id, row.value, row.label));
    return kept.length < (kind.key === HOBBY_KIND ? ABOUT_ME_MAX_HOBBY_ROWS : ABOUT_ME_MAX_ROWS) ? [...kept, line(kind.key, domId, null, '', '')] : kept;
  }

  private reload(): void {
    this.typed.set({});
    this.typedLabels.set({});
    this.details.load();
  }
}
