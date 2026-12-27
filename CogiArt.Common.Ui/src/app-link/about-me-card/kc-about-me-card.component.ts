// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The owner's own details for all apps, on the profile page of the house: every field optional, each changeable and deletable by
 * emptying it, and everything at once after a question. Only changed fields are sent. Shows nothing where the server knows no details.
 * @param notes - Translation keys of the app's own notes under the general one, for what only the app knows
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, ElementRef, inject, Injector, input, OnInit, signal } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { concatMap, finalize, from, toArray } from 'rxjs';
import { KcTimestampPipe, LoadedResource } from '../../core';
import { KC_CONFIRM_DIALOG_TITLE_ID, KC_DIALOG_OPENER, KcConfirmDialogComponent } from '../../core/dialog';
import { kcReportUnsavedInput } from '../../core/unsaved-input/kc-report-unsaved-input.helper';
import { focusCardHeading } from '../../core/focus/kc-focus-card-heading.helper';
import { KcRefuseHeldKeyDirective } from '../../core/refuse-held-key/kc-refuse-held-key.directive';
import { LanguageService } from '../../language';
import { AboutMe } from '../shared/about-me.interface';
import { DataAboutMeService } from '../shared/data-about-me.service';
import { ABOUT_ME_ADDRESS_CHOICES, ABOUT_ME_FIELD_LOOKS } from './kc-about-me-card.constants';
import { AboutMeRow } from './kc-about-me-row.interface';

const SAVE_FAILED_KEY = 'app-link.about-me.save-failed';
const DELETE_FAILED_KEY = 'app-link.about-me.delete-failed';
const DELETE_DIALOG = {
  titleKey: 'app-link.about-me.delete-all-title',
  messageKey: 'app-link.about-me.delete-all-message',
  confirmKey: 'app-link.about-me.delete-all',
};

@Component({
  selector: 'kc-about-me-card',
  hostDirectives: [KcRefuseHeldKeyDirective],
  imports: [TranslateModule, KcTimestampPipe],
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
  protected readonly choices = ABOUT_ME_ADDRESS_CHOICES;
  protected readonly language = inject(LanguageService).language;

  protected readonly rows = computed<readonly AboutMeRow[]>(() =>
    (this.loaded()?.fields ?? [])
      .filter((field) => field.key in ABOUT_ME_FIELD_LOOKS)
      .map((field) => ({ ...field, ...ABOUT_ME_FIELD_LOOKS[field.key], value: this.typed()[field.key] ?? field.value })),
  );

  private readonly changes = computed(() => {
    const stored = new Map((this.loaded()?.fields ?? []).map((field) => [field.key, field.value]));
    return Object.entries(this.typed()).filter(([key, value]) => value !== stored.get(key));
  });

  protected readonly changed = computed(() => this.changes().length > 0);
  protected readonly anything = computed(() => (this.loaded()?.fields ?? []).some((field) => field.value !== ''));

  constructor() {
    kcReportUnsavedInput({ input: () => this.changed() });
  }

  ngOnInit(): void {
    this.details.load();
  }

  /** The names as one list in the language of the page. */
  protected apps(names: readonly string[]): string {
    return new Intl.ListFormat(this.language(), { type: 'conjunction' }).format(names);
  }

  protected type(key: string, event: Event): void {
    const value = (event.target as HTMLInputElement | HTMLSelectElement | HTMLTextAreaElement).value;
    this.errorKey.set(null);
    this.typed.update((typed) => ({ ...typed, [key]: value }));
  }

  protected save(): void {
    if (this.busy() || !this.changed()) return;
    this.busy.set(true);
    this.errorKey.set(null);
    from(this.changes())
      .pipe(
        concatMap(([key, value]) => this.api.save(key, value)),
        toArray(),
        finalize(() => this.busy.set(false)),
      )
      .subscribe({
        next: () => this.reload(),
        error: () => this.errorKey.set(SAVE_FAILED_KEY),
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

  private reload(): void {
    this.typed.set({});
    this.details.load();
  }
}
