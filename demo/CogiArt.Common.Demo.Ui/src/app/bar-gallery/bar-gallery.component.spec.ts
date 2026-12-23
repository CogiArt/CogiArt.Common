// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { importProvidersFrom } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { firstValueFrom } from 'rxjs';
import { kcTranslateLoader, provideCogiArtCommon, UI_LANGUAGES } from '@cogiart/common/core';
import { ThemeService } from '@cogiart/common/theme';
import { DEMO_APP_NAME, DEMO_STORAGE_PREFIX } from '../demo.constants';
import { DemoNotifier } from '../demo-notifier';
import { DemoTranslateLoader } from '../demo-translate-loader';
import { BarGalleryParams } from './bar-gallery-params.interface';
import { BarGalleryComponent } from './bar-gallery.component';

const ROLE_CLASSES = ['kc-bar-role-listen', 'kc-bar-role-write', 'kc-bar-role-conduct'];

describe('BarGalleryComponent', () => {
  let fixture: ComponentFixture<BarGalleryComponent>;

  afterEach(() => fixture.nativeElement.remove());

  const render = async (params: BarGalleryParams): Promise<HTMLElement> => {
    await firstValueFrom(TestBed.inject(TranslateService).use('en'));
    fixture = TestBed.createComponent(BarGalleryComponent);
    document.body.appendChild(fixture.nativeElement);
    fixture.componentRef.setInput('params', params);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  };

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({
      imports: [BarGalleryComponent],
      providers: [
        provideCogiArtCommon({
          storagePrefix: DEMO_STORAGE_PREFIX,
          appName: DEMO_APP_NAME,
          supportedLanguages: UI_LANGUAGES,
          notifier: new DemoNotifier(),
          openSpeechSettings: () => undefined,
        }),
        importProvidersFrom(
          TranslateModule.forRoot({ loader: { provide: TranslateLoader, useFactory: () => kcTranslateLoader(new DemoTranslateLoader()) } }),
        ),
      ],
    });
  });

  it('renders three real kc-bar, one per role, listen then write then conduct, each with dummy text', async () => {
    const element = await render({ active: true, theme: 'light', hint: false, narrow: false, panel: false });

    const rows = Array.from(element.querySelectorAll('kc-bar .kc-bar-row'));
    expect(rows).toHaveLength(3);
    rows.forEach((row, index) => expect(row.classList).toContain(ROLE_CLASSES[index]));
    for (const field of Array.from(element.querySelectorAll<HTMLInputElement>('kc-bar .form-control'))) {
      expect(field.value.length).toBeGreaterThan(0);
    }
    expect(element.querySelectorAll('kc-bar .kc-bar-microphone')).toHaveLength(3);
  });

  it('shows every button, one switchable role icon and one multiline bar with the field focused', async () => {
    const element = await render({ active: true, theme: 'light', hint: false, narrow: false, panel: false });

    expect(element.querySelectorAll('.kc-bar-grip')).toHaveLength(3);
    expect(element.querySelectorAll('.kc-bar-fold')).toHaveLength(3);
    expect(element.querySelectorAll('button.kc-bar-role-icon')).toHaveLength(1);
    expect(element.querySelectorAll('.kc-bar-row-multiline')).toHaveLength(1);
    expect(document.activeElement).toBe(element.querySelector('.kc-bar-row-multiline textarea'));
  });

  it('narrows the page only for the narrow variant', async () => {
    const element = await render({ active: true, theme: 'light', hint: false, narrow: true, panel: false });

    expect(element.querySelector('main')!.classList).toContain('demo-bar-gallery-narrow');
  });

  it('applies the requested theme through the theme service', async () => {
    await render({ active: true, theme: 'dark', hint: false, narrow: false, panel: false });

    expect(TestBed.inject(ThemeService).theme()).toBe('dark');
    expect(document.documentElement.getAttribute('data-theme')).toBe('dark');
  });

  it('without the hint every microphone is usable and no popover is open', async () => {
    const element = await render({ active: true, theme: 'light', hint: false, narrow: false, panel: false });

    expect(element.querySelectorAll('.kc-bar-microphone[aria-disabled="true"]')).toHaveLength(0);
    expect(element.querySelectorAll('.kc-bar-speech-hint-open')).toHaveLength(0);
  });

  it('with the hint every microphone is locked by an unreachable speech service and its popover is open', async () => {
    const element = await render({ active: true, theme: 'light', hint: true, narrow: false, panel: false });

    expect(element.querySelectorAll('.kc-bar-microphone[aria-disabled="true"]')).toHaveLength(3);
    expect(element.querySelectorAll('.kc-bar-speech-hint.kc-bar-speech-hint-open')).toHaveLength(3);
    expect(element.querySelectorAll('kc-speech-local-unreachable-hint')).toHaveLength(3);
  });
});
