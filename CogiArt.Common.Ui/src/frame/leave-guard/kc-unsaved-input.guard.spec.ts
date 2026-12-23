// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { KC_SECTIONS_CONFIG } from '../app-sections/kc-sections-config.token';
import { kcUnsavedInputGuard } from './kc-unsaved-input.guard';
import { KcUnsavedInputService } from '../../core';

@Component({ template: 'page' })
class PageComponent {}

describe('kcUnsavedInputGuard', () => {
  let unsaved = false;
  let harness: RouterTestingHarness;

  const settle = () => new Promise<void>((resolve) => setTimeout(resolve, 50));
  const url = () => TestBed.inject(Router).url;
  const dialogs = () => Array.from(document.querySelectorAll('kc-confirm-dialog'));
  const press = async (selector: string) =>
    (await vi.waitFor(() => {
      const button = dialogs()[0]?.querySelector<HTMLButtonElement>(selector);
      expect(button?.textContent?.trim()).toBeTruthy();
      return button as HTMLButtonElement;
    })).click();

  const start = async () => {
    TestBed.configureTestingModule({
      providers: [
        kcTestConfig(),
        kcTestTranslation(),
        provideRouter([
          { path: 'form', component: PageComponent, canDeactivate: [kcUnsavedInputGuard] },
          { path: 'other', component: PageComponent },
          { path: 'third', component: PageComponent },
        ]),
        { provide: KC_SECTIONS_CONFIG, useValue: { hasUnsavedInput: () => unsaved } },
      ],
    });
    useEnglish();
    harness = await RouterTestingHarness.create('/form');
  };

  beforeEach(() => (unsaved = false));

  afterEach(async () => {
    TestBed.inject(NgbModal).dismissAll();
    await settle();
    TestBed.resetTestingModule();
  });

  it('leaves at once without unsaved input', async () => {
    await start();

    await harness.navigateByUrl('/other');

    expect(url()).toBe('/other');
    expect(dialogs()).toEqual([]);
  });

  it('asks before leaving and stays when the owner cancels', async () => {
    await start();
    unsaved = true;

    const leaving = TestBed.inject(Router).navigateByUrl('/other');
    await settle();
    await vi.waitFor(() => expect(dialogs()[0].textContent).toContain('Discard changes?'));
    await press('.cancel-btn');

    expect(await leaving).toBe(false);
    expect(url()).toBe('/form');
  });

  it('leaves when the owner discards', async () => {
    await start();
    unsaved = true;

    const leaving = TestBed.inject(Router).navigateByUrl('/other');
    await settle();
    await press('.btn-danger');

    expect(await leaving).toBe(true);
    expect(url()).toBe('/other');
  });

  it('keeps one question for a second navigation and goes to the last target', async () => {
    await start();
    unsaved = true;

    void TestBed.inject(Router).navigateByUrl('/other');
    await settle();
    const last = TestBed.inject(Router).navigateByUrl('/third');
    await settle();
    expect(dialogs().length).toBe(1);
    await press('.btn-danger');

    expect(await last).toBe(true);
    expect(url()).toBe('/third');
  });

  it('asks again after a cancelled question', async () => {
    await start();
    unsaved = true;
    const first = TestBed.inject(Router).navigateByUrl('/other');
    await settle();
    await press('.cancel-btn');
    await first;
    await settle();

    void TestBed.inject(Router).navigateByUrl('/other');
    await settle();

    expect(dialogs().length).toBe(1);
  });


  it('asks before leaving while a card reports unsaved input', async () => {
    await start();
    TestBed.inject(KcUnsavedInputService).register({ input: () => true });

    void TestBed.inject(Router).navigateByUrl('/other');
    await settle();

    await vi.waitFor(() => expect(dialogs()[0].textContent).toContain('The unsaved input on this page is lost.'));
    expect(url()).toBe('/form');
  });

  it('says that a value shown once cannot be shown again', async () => {
    await start();
    TestBed.inject(KcUnsavedInputService).register({ once: () => true });

    void TestBed.inject(Router).navigateByUrl('/other');
    await settle();

    await vi.waitFor(() => expect(dialogs()[0].textContent).toContain('cannot be shown again'));
    await press('.cancel-btn');
    expect(url()).toBe('/form');
  });
});
