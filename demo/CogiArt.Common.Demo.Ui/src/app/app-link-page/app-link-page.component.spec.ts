// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { importProvidersFrom } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { firstValueFrom } from 'rxjs';
import { kcTranslateLoader, provideCogiArtCommon, UI_LANGUAGES } from '@cogiart/common/core';
import { DEMO_APP_NAME, DEMO_STORAGE_PREFIX } from '../demo.constants';
import { DemoNotifier } from '../demo-notifier';
import { DemoTranslateLoader } from '../demo-translate-loader';
import { parseAppLinkPageParams } from './app-link-page-params.helper';
import { AppLinkPageComponent } from './app-link-page.component';

describe('AppLinkPageComponent', () => {
  it('reads the settings of the address', () => {
    expect(parseAppLinkPageParams('?page=app-link&theme=dark&state=preview&code=1')).toEqual({ active: true, theme: 'dark', state: 'preview', code: true, role: null });
    expect(parseAppLinkPageParams('?page=app-link&role=write').role).toBe('write');
    expect(parseAppLinkPageParams('?page=x')).toEqual({ active: false, theme: 'light', state: 'active', code: false, role: null });
  });

  it('shows both cards with the fake data and calls no server', async () => {
    TestBed.configureTestingModule({
      imports: [AppLinkPageComponent],
      providers: [
        provideCogiArtCommon({ storagePrefix: DEMO_STORAGE_PREFIX, appName: DEMO_APP_NAME, supportedLanguages: UI_LANGUAGES, notifier: new DemoNotifier() }),
        importProvidersFrom(
          TranslateModule.forRoot({
            loader: { provide: TranslateLoader, useFactory: () => kcTranslateLoader(new DemoTranslateLoader()) },
          }),
        ),
      ],
    });
    await firstValueFrom(TestBed.inject(TranslateService).use('en'));
    const fixture: ComponentFixture<AppLinkPageComponent> = TestBed.createComponent(AppLinkPageComponent);
    fixture.componentRef.setInput('params', { active: true, theme: 'light', state: 'active', code: false, role: null });
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    const host = fixture.nativeElement as HTMLElement;

    expect(host.textContent).toContain('Writing app');
    expect(host.textContent).toContain('Managed in Sample hub');
  });
});
