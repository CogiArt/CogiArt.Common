// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The owner's own details for all apps, on the profile page of the house: every entry optional, each changeable and deletable on its
 * own, and everything at once after a question. Only changed entries are sent; after a save that broke off, what was stored is not
 * sent again and the rest stays typed. Shows nothing where the server knows no details.
 * A kind the server names no app for is left out unless something is stored in it.
 * @param notes - Translation keys of the app's own notes under the general one, for what only the app knows
 */
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, effect, ElementRef, inject, Injector, input, OnInit, signal, untracked, WritableSignal } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { concatMap, finalize, from, tap, toArray } from 'rxjs';
import { KcTimestampPipe, LoadedResource } from '../../core';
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
import { ABOUT_ME_LOOKS, ABOUT_ME_MAX_LABEL_LENGTH, ABOUT_ME_MAX_ROWS } from './kc-about-me-card.constants';
import { AboutMeGroup } from './kc-about-me-group.interface';
import { AboutMeLine } from './kc-about-me-line.interface';

const FAMILY_KINDS: readonly string[] = ['birthYear', 'maritalStatus', 'child'];
const SAVE_FAILED_KEY = 'app-link.about-me.save-failed';
const SAVE_UNREACHABLE_KEY = 'app-link.about-me.save-unreachable';
const REFUSED_VALUE_STATUS = 400;
const DELETE_FAILED_KEY = 'app-link.about-me.delete-failed';
const DELETE_DIALOG = {
  titleKey: 'app-link.about-me.delete-all-title',
  messageKey: 'app-link.about-me.delete-all-message',
  confirmKey: 'app-link.about-me.delete-all',
};

@Component({
  selector: 'kc-about-me-card',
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

  readonly notes = input<readonly string[]>([]);

  private readonly details = new LoadedResource<AboutMe | null>(() => this.api.read(), null, this.destroyRef);
  protected readonly loaded = this.details.value;
  protected readonly busy = signal(false);
  protected readonly errorKey = signal<string | null>(null);
  private readonly typed = signal<Readonly<Record<string, string>>>({});
  private readonly typedLabels = signal<Readonly<Record<string, string>>>({});
  /** Inputs that are stored but not yet read back: they stay on screen and are not sent again. */
  private readonly unshown = signal<readonly string[]>([]);
  protected readonly maxLabelLength = ABOUT_ME_MAX_LABEL_LENGTH;
  protected readonly language = inject(LanguageService).language;

  private readonly blocks = computed<readonly AboutMeBlock[]>(() => {
    const kinds = new Map((this.loaded()?.kinds ?? []).map((kind) => [kind.key, kind]));
    return ABOUT_ME_LOOKS.flatMap((look) => {
      const kind = kinds.get(look.key);
      const unlinked = this.loaded()?.unlinked ?? [];
      const later = kind?.recipients.filter((name) => unlinked.includes(name)) ?? [];
      const shown = kind && (kind.recipients.length > 0 || kind.rows.length > 0);
      return shown ? [{ ...kind, ...look, later, lines: this.linesOf(kind) }] : [];
    });
  });

  protected readonly groups = computed<readonly AboutMeGroup[]>(() =>
    this.blocks().reduce<AboutMeGroup[]>((groups, block) => {
      const titleKey = block.groupKey ?? null;
      const last = groups.at(-1);
      if (titleKey !== null && last?.titleKey === titleKey) {
        return [...groups.slice(0, -1), { ...last, blocks: [...last.blocks, block] }];
      }
      return [...groups, { id: block.key, titleKey, blocks: [block] }];
    }, []),
  );

  /** Every app shown somewhere on the card that has no connection noted for it, once. */
  protected readonly later = computed(() => [...new Set(this.blocks().flatMap((block) => block.later))]);

  /** True while the server knows the family details and names no app for any of them. */
  protected readonly familyHeldBack = computed(() => {
    const family = (this.loaded()?.kinds ?? []).filter((kind) => FAMILY_KINDS.includes(kind.key));
    return family.length > 0 && family.every((kind) => kind.recipients.length === 0);
  });

  protected readonly postalCodeShown = computed(() => this.blocks().some((block) => block.key === 'postalCode'));

  private readonly changes = computed(() =>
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
        return [{ slot: line.slot, entry }];
      }),
    ),
  );

  protected readonly changed = computed(() => this.changes().length > 0);
  protected readonly anything = computed(() => (this.loaded()?.kinds ?? []).some((kind) => kind.rows.length > 0));

  constructor() {
    kcReportUnsavedInput({ input: () => this.changed() });
    effect(() => {
      this.loaded();
      untracked(() => {
        this.forget(this.unshown());
        this.unshown.set([]);
      });
    });
  }

  ngOnInit(): void {
    this.details.load();
  }

  /** The names as one list in the language of the page. */
  protected apps(names: readonly string[]): string {
    return new Intl.ListFormat(this.language(), { type: 'conjunction' }).format(names);
  }

  protected type(slot: string, event: Event): void {
    this.keep(this.typed, slot, event);
  }

  protected typeLabel(slot: string, event: Event): void {
    this.keep(this.typedLabels, slot, event);
  }

  protected save(): void {
    if (this.busy() || !this.changed()) return;
    this.busy.set(true);
    this.errorKey.set(null);
    const stored: string[] = [];
    from(this.changes())
      .pipe(
        concatMap(({ slot, entry }) => this.api.save(entry).pipe(tap({ complete: () => stored.push(slot) }))),
        toArray(),
        finalize(() => this.busy.set(false)),
      )
      .subscribe({
        next: () => this.reload(),
        error: (error: unknown) => {
          this.errorKey.set(
            error instanceof HttpErrorResponse && error.status === REFUSED_VALUE_STATUS ? SAVE_FAILED_KEY : SAVE_UNREACHABLE_KEY,
          );
          if (stored.length === 0) return;
          this.unshown.set(stored);
          this.details.load();
        },
      });
  }

  /** Deletes one row of a kind with several; what is typed elsewhere stays. */
  protected remove(key: string, line: AboutMeLine): void {
    if (this.busy() || line.id === null) return;
    this.busy.set(true);
    this.errorKey.set(null);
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
    this.busy.set(true);
    this.errorKey.set(null);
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
          .subscribe({ next: () => this.reload(), error: () => this.errorKey.set(DELETE_FAILED_KEY) });
      },
      () => this.busy.set(false),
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
    const line = (slot: string, domId: string, id: string | null, value: string, label: string): AboutMeLine => ({
      slot,
      domId,
      id,
      value: this.typed()[slot] ?? value,
      label: this.typedLabels()[slot] ?? label,
    });
    const domId = 'kc-about-me-' + kind.key;
    if (!kind.multiple) {
      return [line(kind.key, domId, null, kind.rows[0]?.value ?? '', kind.rows[0]?.label ?? '')];
    }
    const kept = kind.rows.map((row, index) => line(`${kind.key}|${row.id}`, `${domId}-${index}`, row.id, row.value, row.label));
    return kept.length < ABOUT_ME_MAX_ROWS ? [...kept, line(kind.key, domId, null, '', '')] : kept;
  }

  private reload(): void {
    this.typed.set({});
    this.typedLabels.set({});
    this.details.load();
  }
}
