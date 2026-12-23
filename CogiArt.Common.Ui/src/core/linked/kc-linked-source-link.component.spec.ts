// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DOCUMENT } from '@angular/common';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateService } from '@ngx-translate/core';
import { documentWithShell, FakeShell, fakeShell } from '../../testing/fake-shell.testing';
import { kcTestTranslation } from '../../testing/kc-translation.testing';
import { KcShellBridgeService } from '../shell/kc-shell-bridge.service';
import { KcLinkedSourceLinkComponent } from './kc-linked-source-link.component';
import { KcLinkedSource } from './kc-linked-source.interface';
import { KcLinkedSourceService } from './kc-linked-source.service';

const EAR = { role: 'listen', name: 'Alpha', state: 'answers', handover: true };
const ADDRESS = 'https://home.example.com/';
const withHouse = (): FakeShell => fakeShell(2, true, undefined, undefined, undefined, true);

describe('KcLinkedSourceLinkComponent', () => {
  let shell: FakeShell;
  let fixture: ComponentFixture<KcLinkedSourceLinkComponent>;
  let host: HTMLElement;

  const setup = (fake: FakeShell, source: KcLinkedSource | null): void => {
    shell = fake;
    TestBed.configureTestingModule({
      imports: [KcLinkedSourceLinkComponent],
      providers: [kcTestTranslation(), { provide: DOCUMENT, useValue: documentWithShell(shell) }],
    });
    TestBed.inject(TranslateService).setTranslation('en', { common: { 'linked-open': 'Open {{name}}' } }, true);
    TestBed.inject(TranslateService).use('en');
    TestBed.inject(KcShellBridgeService).start();
    TestBed.inject(KcLinkedSourceService).set(source);
    fixture = TestBed.createComponent(KcLinkedSourceLinkComponent);
    fixture.detectChanges();
    host = fixture.nativeElement as HTMLElement;
  };
  const list = (...roles: unknown[]): void => {
    shell.post({ kc: 2, type: 'roles', self: 'write', roles });
    fixture.detectChanges();
  };
  const press = (): void => host.querySelector<HTMLButtonElement>('button')!.click();

  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  it('without a house names and opens the app the shell knows as the ear, as before', () => {
    setup(fakeShell(), null);
    list(EAR);

    expect(host.textContent).toContain('Alpha');
    press();
    expect(shell.navigations.at(-1)).toBe('/__shell/open?role=listen&page=settings&top=0');
  });

  it('takes the name from the connection and the house as the target when the shell has one', () => {
    setup(withHouse(), { name: 'Our house', address: ADDRESS });
    list(EAR);

    expect(host.textContent).toContain('Our house');
    expect(host.textContent).not.toContain('Alpha');
    press();
    expect(shell.navigations.at(-1)).toBe('/__shell/open?role=home&page=settings&top=0');
  });

  it('keeps the app that carries the name of the connection as the target, also beside a house', () => {
    setup(withHouse(), { name: 'Alpha', address: ADDRESS });
    list(EAR);

    press();
    expect(shell.navigations.at(-1)).toBe('/__shell/open?role=listen&page=settings&top=0');
  });

  it.each([
    ['no house and no ear', () => fakeShell(), { name: 'Our house', address: ADDRESS }],
    ['a house but no connection to name it', withHouse, null],
  ])('shows nothing in a shell with %s', (_label, shellOf, source) => {
    setup(shellOf(), source);
    list();

    expect(host.querySelector('button, a')).toBeNull();
  });

  it('is a plain link to the address of the connection in a browser', () => {
    setup(fakeShell(null, false), { name: 'Our house', address: ADDRESS });

    const link = host.querySelector<HTMLAnchorElement>('a')!;
    expect(link.getAttribute('href')).toBe(ADDRESS);
    expect(link.getAttribute('rel')).toBe('noopener noreferrer');
    expect(link.textContent).toContain('Our house');
  });

  it.each([
    ['no connection', null],
    ['no address', { name: 'Our house', address: null }],
    ['an address that is no web address', { name: 'Our house', address: 'javascript:alert(1)' }],
  ])('shows nothing in a browser with %s', (_label, source) => {
    setup(fakeShell(null, false), source);

    expect(host.querySelector('button, a')).toBeNull();
  });
});
