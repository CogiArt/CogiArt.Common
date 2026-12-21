// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TranslateLoader } from '@ngx-translate/core';
import { firstValueFrom, Observable, of } from 'rxjs';
import { KcTranslateLoader } from './kc-translate-loader';
import { TranslationCatalogue } from './translation-catalogue.type';

class AppLoader implements TranslateLoader {
  readonly asked: string[] = [];

  constructor(private readonly texts: TranslationCatalogue) {}

  getTranslation(lang: string): Observable<TranslationCatalogue> {
    this.asked.push(lang);
    return of(this.texts);
  }
}

describe('KcTranslateLoader', () => {
  it('merges the library texts of the language with the texts of the app', async () => {
    const texts = await firstValueFrom(new KcTranslateLoader(new AppLoader({ 'app.title': 'Titel' }), 'MyApp').getTranslation('de'));

    expect(texts['theme.dark']).toBe('Dunkel');
    expect(texts['profile.settings.title']).toBe('Persönliche Einstellungen');
    expect(texts['app.title']).toBe('Titel');
  });

  it('lets an app text override a library text of the same key', async () => {
    const loader = new KcTranslateLoader(new AppLoader({ 'theme.dark': 'Nacht' }), 'MyApp');

    const texts = await firstValueFrom(loader.getTranslation('de'));

    expect(texts['theme.dark']).toBe('Nacht');
  });

  it('fills the app name into the library texts that name the app', async () => {
    const texts = await firstValueFrom(new KcTranslateLoader(new AppLoader({}), 'MyApp').getTranslation('en'));

    expect(texts['profile.settings.preferences-save-error']).toContain('MyApp tries again');
    expect(texts['profile.settings.preferences-save-error']).not.toContain('{{');
  });

  it('uses the English library texts for a language it has no texts for, and asks the app for that language', async () => {
    const app = new AppLoader({});

    const texts = await firstValueFrom(new KcTranslateLoader(app, 'MyApp').getTranslation('es'));

    expect(texts['theme.dark']).toBe('Dark');
    expect(app.asked).toEqual(['es']);
  });
});
