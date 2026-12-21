// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Device events": the device audit of the owner, newest first, one page at a time (20 rows, back and forward, a full page offers
 * older rows): when, what happened, the device name, and the address only as "same as the device's last one" or "another". Readable in
 * a session restricted after a recovery sign-in.
 * @param page - The page shown, counted from 1
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { KcIconCommandDirective, KcTimestampPipe, LoadedResource } from '../../core';
import { LanguageService } from '../../language';
import { DEVICES_ICONS } from '../card/devices-icons.constants';
import { DataDevicesService } from '../shared/data-devices.service';
import { DeviceEvent } from '../shared/device-event.interface';
import { DEVICE_EVENT_ADDRESS_KEYS, DEVICE_EVENT_KIND_KEYS, DEVICE_EVENT_OTHER_KIND_KEY } from '../shared/device-event-keys.constants';

const PAGE_SIZE = 20;

@Component({
  selector: 'kc-device-events-card',
  imports: [TranslateModule, FaIconComponent, KcIconCommandDirective, KcTimestampPipe],
  templateUrl: './kc-device-events-card.component.html',
  styleUrl: './kc-device-events-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcDeviceEventsCardComponent implements OnInit {
  private readonly api = inject(DataDevicesService);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly page = signal(1);
  private readonly resource = new LoadedResource<readonly DeviceEvent[] | null>(
    () => this.api.events(this.page(), PAGE_SIZE),
    null,
    this.destroyRef,
  );
  protected readonly events = this.resource.value;
  protected readonly loading = this.resource.loading;
  protected readonly errorKey = this.resource.errorKey;
  protected readonly language = inject(LanguageService).language;
  protected readonly icons = DEVICES_ICONS;
  protected readonly hasNext = computed(() => this.events()?.length === PAGE_SIZE);

  ngOnInit(): void {
    this.resource.load();
  }

  protected reload(): void {
    this.resource.load();
  }

  protected go(step: number): void {
    this.page.update((value) => Math.max(1, value + step));
    this.resource.load();
  }

  protected kindKey(event: DeviceEvent): string {
    return DEVICE_EVENT_KIND_KEYS[event.kind] ?? DEVICE_EVENT_OTHER_KIND_KEY;
  }

  protected addressKey(event: DeviceEvent): string | null {
    return event.address === null ? null : (DEVICE_EVENT_ADDRESS_KEYS[event.address] ?? null);
  }
}
