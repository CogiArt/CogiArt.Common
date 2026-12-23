// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { importProvidersFrom } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { firstValueFrom } from 'rxjs';
import { kcTranslateLoader, provideCogiArtCommon, UI_LANGUAGES } from '@cogiart/common/core';
import { DEMO_APP_NAME, DEMO_STORAGE_PREFIX } from '../demo.constants';
import { DemoNotifier } from '../demo-notifier';
import { DemoTranslateLoader } from '../demo-translate-loader';
import { FramePageComponent } from './frame-page.component';

describe('FramePageComponent', () => {
  let fixture: ComponentFixture<FramePageComponent>;
  let host: HTMLElement;

  beforeEach(async () => {
    localStorage.clear();
    TestBed.configureTestingModule({
      imports: [FramePageComponent],
      providers: [
        provideCogiArtCommon({ storagePrefix: DEMO_STORAGE_PREFIX, appName: DEMO_APP_NAME, supportedLanguages: UI_LANGUAGES, notifier: new DemoNotifier() }),
        provideRouter([{ path: '**', children: [] }]),
        importProvidersFrom(
          TranslateModule.forRoot({
            loader: { provide: TranslateLoader, useFactory: () => kcTranslateLoader(new DemoTranslateLoader()) },
          }),
        ),
      ],
    });
    await firstValueFrom(TestBed.inject(TranslateService).use('en'));
    fixture = TestBed.createComponent(FramePageComponent);
    fixture.componentRef.setInput('params', { active: true, theme: 'light', role: 'listen', parts: false, panelOpen: false, problem: false });
    fixture.detectChanges();
    host = fixture.nativeElement as HTMLElement;
  });

  const visit = async (url: string): Promise<void> => {
    await TestBed.inject(Router).navigateByUrl(url);
    await fixture.whenStable();
    fixture.detectChanges();
  };

  it('shows the frame with sample pages, filter options, a count and sample content', async () => {
    await visit('/notes');

    expect(host.querySelectorAll('.kc-frame-nav-main a').length).toBeGreaterThan(1);
    expect(host.querySelector('.kc-frame-search')).not.toBeNull();
    expect(host.querySelector('.kc-frame-filter')).not.toBeNull();
    expect(host.querySelector('.kc-frame-badge')).not.toBeNull();
    expect(host.querySelectorAll('footer a').length).toBeGreaterThan(1);
    expect(host.querySelector('main')?.textContent?.trim().length).toBeGreaterThan(0);
  });

  it('shows a page title over note cards on a list page', async () => {
    await visit('/notes');

    expect(host.querySelector('main kc-page-title h1')?.textContent?.trim()).toBe('Notes');
    expect(host.querySelectorAll('kc-note-card').length).toBeGreaterThan(1);
    expect(host.querySelector('kc-settings-card')).toBeNull();
  });

  it('shows foldable sections with settings cards on the settings page', async () => {
    await visit('/settings');

    expect(host.querySelector('main kc-page-title h1')?.textContent?.trim()).toBe('Settings');
    expect(host.querySelectorAll('kc-settings-card').length).toBeGreaterThan(1);
    const toggle = host.querySelector<HTMLButtonElement>('kc-section-header button');
    const body = (): HTMLElement | null => host.querySelector('#' + toggle?.getAttribute('aria-controls'));
    expect(body()?.hidden).toBe(false);

    toggle?.click();
    fixture.detectChanges();

    expect(body()?.hidden).toBe(true);
  });

  it('hides search and filter on profile and settings', async () => {
    for (const url of ['/settings', '/profile']) {
      await visit(url);

      expect(host.querySelector('.kc-frame-search')).toBeNull();
      expect(host.querySelector('.kc-frame-filter')).toBeNull();
    }
  });

  it('shows the own header parts of the frame when asked: panel, header control, picture and room for a bar', async () => {
    fixture.componentRef.setInput('params', { active: true, theme: 'light', role: 'listen', parts: true, panelOpen: true, problem: false });
    await visit('/notes');

    expect(host.querySelector('.kc-frame-bell-panel')).not.toBeNull();
    expect(host.querySelector('.kc-frame-slot button')).not.toBeNull();
    expect(host.querySelector('.kc-frame-nav-picture')).not.toBeNull();
    expect(host.querySelector('.kc-frame-main-bar-space')).not.toBeNull();
  });

  it('marks the bell with the problem state when asked', async () => {
    fixture.componentRef.setInput('params', { active: true, theme: 'light', role: 'listen', parts: true, panelOpen: false, problem: true });
    await visit('/notes');

    expect(host.querySelector('.kc-frame-bell-problem')).not.toBeNull();
  });
});
