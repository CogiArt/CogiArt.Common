// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Devices" of the settings page (kc-device-card): the owner connects the app's client (a desktop shell, a browser extension) with
 * a one-time code and manages the paired devices. The intro says what a paired device can do (the app's text). "Connect a device" opens
 * the pairing panel (kc-pairing-dialog); when it reports a paired device the list is reloaded and the success goes to KC_NOTIFIER. The
 * list shows each device by the owner's label (else the client's own name; with a label the client's name below it), the platform words,
 * the scope (the app's word for it when it brings devices.scope-name.<scope>), paired, last used (or "never used"), the address of the
 * last use and the browser origin it is bound to, so the owner can spot a stranger, and the state. An active device can be renamed
 * inline (Enter saves, Escape cancels) and revoked after a question (destructive confirm dialog via KC_DIALOG_OPENER). A refusal is
 * shown above the list; a session opened with a recovery code reads the restriction text. The card provides the page service.
 * @param editingId - The device whose label is being edited; null when none
 * @param editLabel - The text of the inline label field
 * @param pairing - True while the pairing panel is open
 * @param busy - A write is running or its question is open
 * @param errorKey - i18n key of a refusal; null when there is none
 */
import { ChangeDetectionStrategy, Component, DestroyRef, inject, Injector, OnInit, signal, ElementRef } from '@angular/core';
import { focusAfterRender } from '../../core/focus/kc-focus-after-render.helper';
import { focusCardHeading } from '../../core/focus/kc-focus-card-heading.helper';
import { KcRefuseHeldKeyDirective } from '../../core/refuse-held-key/kc-refuse-held-key.directive';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { finalize, Observable } from 'rxjs';
import { KC_NOTIFIER, KcIconCommandDirective, KcTimestampPipe } from '../../core';
import { KC_CONFIRM_DIALOG_TITLE_ID, KC_DIALOG_OPENER, KcConfirmDialogComponent } from '../../core/dialog';
import { KcExplanationComponent } from '../../core/explanation';
import { LanguageService } from '../../language';
import { DeviceState } from '../shared/device-state.type';
import { DevicesLimits } from '../shared/devices-limits.constants';
import { DevicesWriteResult } from '../shared/devices-write-result.interface';
import { PairedDevice } from '../shared/paired-device.interface';
import { KcPairingDialogComponent } from '../pairing/kc-pairing-dialog.component';
import { DevicePageService } from './device-page.service';
import { DEVICES_ICONS } from './devices-icons.constants';
import { kcReportUnsavedInput } from '../../core/unsaved-input/kc-report-unsaved-input.helper';

const STATE_KEYS: Readonly<Record<DeviceState, string>> = {
  Active: 'devices.state.active',
  Expired: 'devices.state.expired',
  Revoked: 'devices.state.revoked',
};

const SCOPE_NAME_KEY_PREFIX = 'devices.scope-name.';
const REVOKE_TITLE_KEY = 'devices.revoke-title';
const REVOKE_MESSAGE_KEY = 'devices.revoke-message';
const REVOKE_CONFIRM_KEY = 'devices.revoke';
const REVOKED_KEY = 'devices.revoked';
const PAIRED_KEY = 'devices.paired-done';
const PLATFORM_SEPARATOR = ' · ';

@Component({
  selector: 'kc-device-card',
  hostDirectives: [KcRefuseHeldKeyDirective],
  imports: [TranslateModule, FaIconComponent, KcIconCommandDirective, KcExplanationComponent, KcTimestampPipe, KcPairingDialogComponent],
  providers: [DevicePageService],
  templateUrl: './kc-device-card.component.html',
  styleUrl: './kc-device-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcDeviceCardComponent implements OnInit {
  private readonly focusRoot = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  protected readonly page = inject(DevicePageService);
  protected readonly language = inject(LanguageService).language;
  protected readonly icons = DEVICES_ICONS;
  protected readonly labelMaxLength = DevicesLimits.LABEL_MAX_LENGTH;
  private readonly dialogs = inject(KC_DIALOG_OPENER);
  private readonly injector = inject(Injector);
  private readonly notifier = inject(KC_NOTIFIER);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly editingId = signal<string | null>(null);
  protected readonly editLabel = signal('');
  protected readonly pairing = signal(false);
  protected readonly busy = signal(false);
  protected readonly errorKey = signal<string | null>(null);

  constructor() {
    kcReportUnsavedInput({ input: () => this.renameChanged() });
  }

  ngOnInit(): void {
    this.page.load();
  }

  protected title(device: PairedDevice): string {
    return device.label ?? device.name;
  }

  protected platform(device: PairedDevice): string | null {
    const words = [device.os, device.arch].filter((word): word is string => word !== null);
    return words.length === 0 ? null : words.join(PLATFORM_SEPARATOR);
  }

  protected stateKey(device: PairedDevice): string {
    return STATE_KEYS[device.state];
  }

  protected scopeNameKey(scope: string): string {
    return SCOPE_NAME_KEY_PREFIX + scope;
  }

  protected openPairing(): void {
    this.errorKey.set(null);
    this.pairing.set(true);
    this.focus('#kc-pairing-label');
  }

  protected closePairing(): void {
    this.pairing.set(false);
    this.focus('#kc-devices-connect');
  }

  protected onPaired(): void {
    this.closePairing();
    this.page.reloadDevices();
    this.notifier.success?.(PAIRED_KEY);
  }

  protected startRename(device: PairedDevice): void {
    this.errorKey.set(null);
    this.editingId.set(device.id);
    this.editLabel.set(device.label ?? '');
    this.focus(`[data-device="${device.id}"] .rename-input`);
  }

  private renameChanged(): boolean {
    const device = this.page.devices().find((candidate) => candidate.id === this.editingId());
    return device !== undefined && this.editLabel().trim() !== (device.label ?? '');
  }

  protected cancelRename(): void {
    const id = this.editingId();
    this.editingId.set(null);
    if (id !== null) this.focus(`[data-device="${id}"] .device-rename`);
  }

  protected saveRename(device: PairedDevice): void {
    if (this.busy()) return;
    this.send(this.page.rename(device.id, this.editLabel()), () => this.cancelRename());
  }

  protected revoke(device: PairedDevice): void {
    if (this.busy()) return;
    this.busy.set(true);
    this.errorKey.set(null);
    const dialog = this.dialogs.open(KcConfirmDialogComponent, {
      injector: this.injector,
      titleId: KC_CONFIRM_DIALOG_TITLE_ID,
      configure: (confirm) =>
        confirm.configure({
          titleKey: REVOKE_TITLE_KEY,
          messageKey: REVOKE_MESSAGE_KEY,
          messageParams: { label: this.title(device) },
          confirmKey: REVOKE_CONFIRM_KEY,
        }),
    });
    dialog.result.then(
      () => {
        focusCardHeading(this.focusRoot);
        this.send(this.page.revoke(device.id), () => this.notifier.success?.(REVOKED_KEY));
      },
      () => this.busy.set(false),
    );
  }

  private send(write: Observable<DevicesWriteResult>, onSuccess: () => void): void {
    this.busy.set(true);
    write
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        if (result.sessionEnded || result.handledByApp === true) return;
        const key = result.errorKey ?? result.labelErrorKey ?? result.scopeErrorKey;
        this.errorKey.set(key);
        if (key === null) onSuccess();
      });
  }

  private focus(selector: string): void {
    focusAfterRender(this.injector, this.focusRoot, selector);
  }
}
