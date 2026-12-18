// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { settle, textOf } from '../../testing/dom.testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { DeviceEvent } from '../shared/device-event.interface';
import { KcDeviceEventsCardComponent } from './kc-device-events-card.component';

const FIRST_PAGE_URL = '/api/devices/events?page=1&pageSize=20';
const EVENT: DeviceEvent = {
  id: 'e1',
  occurredUtc: '2026-12-18T09:00:00Z',
  kind: 'Paired',
  deviceId: 'd1',
  deviceName: 'DESKTOP-42',
  address: 'Same',
};

describe('KcDeviceEventsCardComponent', () => {
  let fixture: ComponentFixture<KcDeviceEventsCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const create = async (): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [KcDeviceEventsCardComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), kcTestConfig(), kcTestTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(KcDeviceEventsCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const rows = (): string[] => Array.from(host.querySelectorAll('.event-row')).map((row) => textOf(row));

  afterEach(() => {
    http.verify();
    TestBed.resetTestingModule();
  });

  it('shows every kind as text, the device name and the address only as same or other, never a stored value', async () => {
    await create();
    const kinds: DeviceEvent['kind'][] = [
      'Paired',
      'Renamed',
      'Revoked',
      'SelfRevoked',
      'RevokedWithSessions',
      'CodeBurnt',
      'CodeCreated',
      'CodeCancelled',
    ];
    http.expectOne(FIRST_PAGE_URL).flush([
      ...kinds.map((kind, index) => ({ ...EVENT, id: `e${index}`, kind, address: index === 1 ? 'Other' : index === 6 ? null : 'Same' })),
      { ...EVENT, id: 'x', kind: 'SomethingNew', deviceId: null, deviceName: null, address: null, ipHash: 'abcdef0123' },
    ]);
    await settle(fixture);

    const shown = rows();
    expect(shown).toHaveLength(9);
    expect(shown[0]).toContain('Device paired');
    expect(shown[0]).toContain('DESKTOP-42');
    expect(shown[0]).toContain("Same address as the device's last one");
    expect(shown[1]).toContain('Device renamed');
    expect(shown[1]).toContain('Other address');
    expect(shown[2]).toContain('Device revoked');
    expect(shown[3]).toContain('Device revoked itself');
    expect(shown[4]).toContain('Device revoked with its sessions');
    expect(shown[5]).toContain('Code invalid after wrong entries');
    expect(shown[6]).toContain('Pairing code shown');
    expect(shown[6]).not.toContain('address');
    expect(shown[7]).toContain('Pairing code cancelled');
    expect(shown[8]).toContain('Other event');
    expect(textOf(host)).not.toContain('abcdef0123');
  });

  it('pages to older rows while a page is full and reloads after an error', async () => {
    await create();
    http.expectOne(FIRST_PAGE_URL).flush(Array.from({ length: 20 }, (_, index) => ({ ...EVENT, id: `e${index}` })));
    await settle(fixture);
    const older = host.querySelector('#kc-device-events-older') as HTMLButtonElement;
    expect(older.disabled).toBe(false);
    expect((host.querySelector('#kc-device-events-newer') as HTMLButtonElement).disabled).toBe(true);

    older.click();
    await settle(fixture);
    http.expectOne('/api/devices/events?page=2&pageSize=20').flush([EVENT]);
    await settle(fixture);
    expect((host.querySelector('#kc-device-events-older') as HTMLButtonElement).disabled).toBe(true);
    expect(textOf(host)).toContain('Page 2');

    (host.querySelector('#kc-device-events-newer') as HTMLButtonElement).click();
    await settle(fixture);
    http.expectOne(FIRST_PAGE_URL).flush('boom', { status: 500, statusText: 'Server Error' });
    await settle(fixture);
    expect(host.querySelector('#kc-device-events-error')).not.toBeNull();

    (host.querySelector('#kc-device-events-reload') as HTMLButtonElement).click();
    await settle(fixture);
    http.expectOne(FIRST_PAGE_URL).flush([]);
    await settle(fixture);
    expect(host.querySelector('#kc-device-events-error')).toBeNull();
    expect(textOf(host.querySelector('#kc-device-events-empty') as HTMLElement)).toContain('No device event yet.');
  });
});
