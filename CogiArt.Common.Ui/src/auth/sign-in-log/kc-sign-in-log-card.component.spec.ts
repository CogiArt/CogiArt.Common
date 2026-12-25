// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { settle, textOf } from '../../testing/dom.testing';
import { configureAuthTest } from '../shared/auth-test-setup.testing';
import { SessionStateService } from '../shared/session-state.service';
import { SignInEvent } from '../shared/sign-in-event.interface';
import { KcSignInLogCardComponent } from './kc-sign-in-log-card.component';

const EVENT: SignInEvent = {
  occurredUtc: '2026-12-18T09:00:00Z',
  kind: 0,
  outcome: 0,
  method: 1,
  ip: '203.0.113.7',
  devicePlatform: 4,
  deviceBrowser: 3,
  currentSession: true,
};

describe('KcSignInLogCardComponent', () => {
  let fixture: ComponentFixture<KcSignInLogCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  afterEach(() => {
    http.verify();
    TestBed.resetTestingModule();
  });

  it('lists the rows with kind, outcome, method, device and address, and pages to older rows', async () => {
    http = configureAuthTest(KcSignInLogCardComponent).http;
    fixture = TestBed.createComponent(KcSignInLogCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
    http.expectOne('/api/session/events?page=1&pageSize=20').flush({
      items: [EVENT, { ...EVENT, kind: 99, outcome: 1, method: null, ip: null, devicePlatform: 0, deviceBrowser: 0, currentSession: false }],
      totalCount: 25,
      page: 1,
      pageSize: 20,
    });
    await settle(fixture);

    const rows = Array.from(host.querySelectorAll('.event-row')).map((row) => textOf(row));
    expect(rows[0]).toContain('Sign-in');
    expect(rows[0]).toContain('Succeeded');
    expect(rows[0]).toContain('This session');
    expect(rows[0]).toContain('Password and code');
    expect(rows[0]).toContain('Windows · Edge · 203.0.113.7');
    expect(rows[1]).toContain('Other event');
    expect(rows[1]).toContain('Failed');
    expect(rows[1]).toContain('Unknown device');

    (host.querySelector('#kc-sign-in-log-older') as HTMLButtonElement).click();
    await settle(fixture);
    http.expectOne('/api/session/events?page=2&pageSize=20').flush({ items: [EVENT], totalCount: 25, page: 2, pageSize: 20 });
    await settle(fixture);
    expect((host.querySelector('#kc-sign-in-log-older') as HTMLButtonElement).disabled).toBe(true);
  });

  it.each([
    [true, 'Change your password at the shared sign-in and sign out everywhere there.'],
    [false, 'Change your password.'],
  ])('with signInAtHouse %s says of unknown entries: %s', async (signInAtHouse, advice) => {
    http = configureAuthTest(KcSignInLogCardComponent, [{ provide: SessionStateService, useValue: { state: signal({ signInAtHouse }) } }]).http;
    fixture = TestBed.createComponent(KcSignInLogCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
    http.expectOne('/api/session/events?page=1&pageSize=20').flush({ items: [], totalCount: 0, page: 1, pageSize: 20 });
    await settle(fixture);

    expect(textOf(host)).toContain(`Entries you do not know? ${advice}`);
  });

  it('names the taking over of the sign-in', async () => {
    http = configureAuthTest(KcSignInLogCardComponent).http;
    fixture = TestBed.createComponent(KcSignInLogCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
    http.expectOne('/api/session/events?page=1&pageSize=20').flush({
      items: [{ ...EVENT, kind: 10007 }],
      totalCount: 1,
      page: 1,
      pageSize: 20,
    });
    await settle(fixture);

    expect(textOf(host.querySelector('.event-row') as Element)).toContain('Sign-in taken over');
  });

  it('names the creation and the use of an emergency link', async () => {
    http = configureAuthTest(KcSignInLogCardComponent).http;
    fixture = TestBed.createComponent(KcSignInLogCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
    http.expectOne('/api/session/events?page=1&pageSize=20').flush({
      items: [
        { ...EVENT, kind: 10006, method: 5 },
        { ...EVENT, kind: 10005, method: 5 },
      ],
      totalCount: 2,
      page: 1,
      pageSize: 20,
    });
    await settle(fixture);

    const rows = Array.from(host.querySelectorAll('.event-row')).map((row) => textOf(row));
    expect(rows[0]).toContain('Opened with an emergency link');
    expect(rows[1]).toContain('Emergency link created');
  });
});