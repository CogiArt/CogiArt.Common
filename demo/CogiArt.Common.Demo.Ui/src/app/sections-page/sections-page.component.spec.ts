// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { importProvidersFrom } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { firstValueFrom } from 'rxjs';
import { kcTranslateLoader, provideCogiArtCommon, UI_LANGUAGES } from '@cogiart/common/core';
import { DEMO_APP_NAME, DEMO_STORAGE_PREFIX } from '../demo.constants';
import { DemoNotifier } from '../demo-notifier';
import { DemoTranslateLoader } from '../demo-translate-loader';
import { SectionsPageComponent } from './sections-page.component';
import { parseSectionsPageParams } from './sections-page-params.helper';

describe('SectionsPageComponent', () => {
  const render = async (variant: 'rows' | 'silent' | 'plain', view: 'settings' | 'profile' = 'settings'): Promise<HTMLElement> => {
    localStorage.clear();
    TestBed.configureTestingModule({
      imports: [SectionsPageComponent],
      providers: [
        provideCogiArtCommon({ storagePrefix: DEMO_STORAGE_PREFIX, appName: DEMO_APP_NAME, supportedLanguages: UI_LANGUAGES, notifier: new DemoNotifier() }),
        provideRouter([{ path: '**', children: [] }]),
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useFactory: () => kcTranslateLoader(new DemoTranslateLoader()) } })),
      ],
    });
    await firstValueFrom(TestBed.inject(TranslateService).use('en'));
    const fixture = TestBed.createComponent(SectionsPageComponent);
    fixture.componentRef.setInput('params', { active: true, theme: 'light', variant, view });
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  };

  it('reads the variant and the theme from the address', () => {
    expect(parseSectionsPageParams('').active).toBe(false);
    expect(parseSectionsPageParams('?page=sections')).toEqual({ active: true, theme: 'light', variant: 'rows', view: 'settings' });
    expect(parseSectionsPageParams('?page=sections&theme=dark&variant=plain')).toEqual({ active: true, theme: 'dark', variant: 'plain', view: 'settings' });
  });

  it('shows two rows around the own section', async () => {
    const host = await render('rows');

    expect(host.querySelectorAll('button.kc-sections-open')).toHaveLength(2);
    expect(host.querySelectorAll('kc-settings-card').length).toBeGreaterThan(0);
  });

  it('shows a silent app and a failed jump', async () => {
    const host = await render('silent');

    expect(host.querySelector('.kc-sections-silent')).not.toBeNull();
    expect(host.querySelector('[role="alert"]')).not.toBeNull();
  });

  it('shows the cards of all apps and of the own app in the card grid, on both pages', async () => {
    for (const view of ['settings', 'profile'] as const) {
      TestBed.resetTestingModule();
      const host = await render('rows', view);

      expect(host.querySelectorAll('#kc-section-all .container-profilline kc-settings-card, #kc-section-all kc-appearance-card').length).toBeGreaterThan(0);
      expect(host.querySelectorAll('#kc-section-write .container-profilline kc-settings-card').length).toBeGreaterThan(0);
    }
  });

  it('shows the plain browser without rows', async () => {
    const host = await render('plain');

    expect(host.querySelector('.kc-sections-row')).toBeNull();
    expect(host.querySelector('h2')?.textContent?.trim()).toBe('General');
  });
});
