// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { SpeechGlossary } from '../shared/speech-glossary.interface';
import { settle, textOf, typeInto } from '../../testing/dom.testing';
import type { Mock } from 'vitest';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { SpeechGlossaryCardComponent } from './speech-glossary-card.component';
import { KC_ERROR_HANDLED_BY_APP } from '../../core';
import { APP_HANDLED_BODY, APP_HANDLED_STATUS, handledByTestApp } from '../../testing/handled-by-app.testing';
import { KcUnsavedInputService } from '../../core';

const URL = '/api/speech/glossary';
const ID = '6f1c2b8e-1d2a-4c55-9a7e-0b1f2e3d4c5a';
const OTHER_ID = '0b1f2e3d-4c5a-4c55-9a7e-6f1c2b8e1d2a';
const LIST: SpeechGlossary = {
  builtIn: [
    { term: 'Auditus', mishearings: ['Distil'] },
    { term: 'Klacksy', mishearings: ['Klaxi'] },
  ],
  own: [
    { id: ID, term: 'Gasparoli', mishearings: ['Gasparolli', 'Gaspar Oli'] },
    { id: OTHER_ID, term: 'Hostpoint', mishearings: [] },
  ],
};
const NO_CONTENT = { status: 204, statusText: 'No Content' };

describe('SpeechGlossaryCardComponent', () => {
  let fixture: ComponentFixture<SpeechGlossaryCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let notifier: { error: Mock<(textKey: string) => void>; success: Mock<(textKey: string) => void> };

  const providers = () => {
    notifier = { error: vi.fn<(textKey: string) => void>(), success: vi.fn<(textKey: string) => void>() };
    return [provideHttpClient(), provideHttpClientTesting(), kcTestConfig({ notifier }), kcTestTranslation()];
  };

  const create = async (glossary: SpeechGlossary | null = LIST): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [SpeechGlossaryCardComponent],
      providers: providers(),
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(SpeechGlossaryCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
    if (glossary === null) {
      http.expectOne(URL).flush(null, { status: 500, statusText: 'x' });
    } else {
      http.expectOne(URL).flush(glossary);
    }
    await settle(fixture);
  };

  const field = <T extends HTMLElement>(id: string): T => host.querySelector(`#${id}`) as T;
  const rows = (): HTMLElement[] => Array.from(host.querySelectorAll<HTMLElement>('.entry-row'));
  const click = async (element: HTMLElement): Promise<void> => {
    element.click();
    await settle(fixture);
  };
  const type = async (id: string, value: string): Promise<void> => {
    const input = field<HTMLInputElement>(id);
    input.value = value;
    input.dispatchEvent(new Event('input'));
    await settle(fixture);
  };
  const write = (method: string): TestRequest => http.expectOne((request) => request.method === method);
  const answer = async (request: TestRequest, body: object | null, init: { status: number; statusText: string }): Promise<void> => {
    request.flush(body, init);
    await settle(fixture);
  };
  const reload = async (glossary: SpeechGlossary = LIST): Promise<void> => {
    http.expectOne((request) => request.method === 'GET' && request.url === URL).flush(glossary);
    await settle(fixture);
  };

  afterEach(() => {
    http.verify();
    TestBed.resetTestingModule();
  });

  describe('the card', () => {
    it('lists the names of a linked app read-only and marks own entries it replaces', async () => {
      await create({
        builtIn: [],
        own: [{ id: '1', term: 'Ada', mishearings: ['Aida'], overridden: true }],
        shared: [{ term: 'Ada', mishearings: ['Eder'] }],
      });

      expect(host.querySelectorAll('#kc-glossary-shared li').length).toBe(1);
      expect(host.querySelectorAll('#kc-glossary-shared button').length).toBe(0);
      expect(textOf(host.querySelector('#kc-glossary-list .entry-overridden'))).toContain('linked app');
    });

    it('has the title, the intro, the built-in names in one line and the own entries', async () => {
      await create();

      expect(textOf(host.querySelector('h3#kc-glossary-title'))).toBe('Name list');
      expect(textOf(field('kc-glossary-intro'))).toContain('only as a whole word');
      expect(textOf(field('kc-glossary-built-in'))).toBe('Built in: Auditus, Klacksy');
      expect(rows().map((row) => [textOf(row.querySelector('.entry-term')), textOf(row.querySelector('.entry-mishearings'))])).toEqual([
        ['Gasparoli', 'Gasparolli, Gaspar Oli'],
        ['Hostpoint', ''],
      ]);
    });

    it('An_app_without_built_ins_lists_an_empty_built_in_line', async () => {
      await create({ builtIn: [], own: LIST.own });

      expect(field('kc-glossary-built-in')).toBeNull();
      expect(rows().length).toBe(2);
    });

    it('has no form and no save button', async () => {
      await create();

      expect(host.querySelector('form')).toBeNull();
      expect(host.querySelector('button[type="submit"]')).toBeNull();
    });

    it('offers the commands as icons with a tooltip and an accessible name', async () => {
      await create();

      const commands = [field<HTMLButtonElement>('kc-glossary-add'), rows()[0].querySelector<HTMLButtonElement>('.entry-edit'), rows()[0].querySelector<HTMLButtonElement>('.entry-remove')];
      expect(commands.map((button) => button?.getAttribute('aria-label'))).toEqual(['Add a name', 'Edit entry', 'Delete entry']);
      expect(commands.map((button) => button?.getAttribute('title'))).toEqual(['Add a name', 'Edit entry', 'Delete entry']);
      for (const button of commands) {
        expect(button?.querySelector('fa-icon')).not.toBeNull();
        expect(textOf(button)).toBe('');
      }
    });

    it('says that there are no own entries yet and hides the built-in line when there are none', async () => {
      await create({ builtIn: [], own: [] });

      expect(textOf(field('kc-glossary-empty'))).toBe('No names of your own yet.');
      expect(field('kc-glossary-built-in')).toBeNull();
      expect(field('kc-glossary-list')).toBeNull();
    });

    it('shows a load error with an icon command to load again', async () => {
      await create(null);

      expect(textOf(field('kc-glossary-load-error'))).toBe('That did not work. Please try again.');
      expect(field<HTMLButtonElement>('kc-glossary-add').disabled).toBe(true);

      await click(field('kc-glossary-reload'));
      await reload();

      expect(field('kc-glossary-load-error')).toBeNull();
      expect(rows().length).toBe(2);
    });

    it('shows the loading state in a live region', async () => {
      TestBed.configureTestingModule({
        imports: [SpeechGlossaryCardComponent],
        providers: providers(),
      });
      useEnglish();
      http = TestBed.inject(HttpTestingController);
      fixture = TestBed.createComponent(SpeechGlossaryCardComponent);
      host = fixture.nativeElement as HTMLElement;
      await settle(fixture);

      const state = host.querySelector('.load-state');
      expect(state?.getAttribute('role')).toBe('status');
      expect(textOf(state)).toBe('Loading …');
      http.expectOne(URL).flush(LIST);
    });
  });

  describe('adding a name', () => {
    it('opens the editor, sends the trimmed name and the split mishearings, closes it and shows a toast', async () => {
      await create();

      const focus = vi.spyOn(HTMLInputElement.prototype, 'focus');
      await click(field('kc-glossary-add'));
      expect(field('kc-glossary-editor')).not.toBeNull();
      expect(focus.mock.contexts).toContain(field('kc-glossary-term'));
      focus.mockRestore();
      await type('kc-glossary-term', '  Heribert ');
      await type('kc-glossary-mishearings', ' Heribär , , Herr Bert,');
      await click(field('kc-glossary-save'));

      const post = write('POST');
      expect(post.request.url).toBe(URL);
      expect(post.request.body).toEqual({ term: 'Heribert', mishearings: ['Heribär', 'Herr Bert'] });
      expect(field<HTMLButtonElement>('kc-glossary-save').disabled).toBe(true);

      await answer(post, { id: 'new-id', term: 'Heribert', mishearings: ['Heribär', 'Herr Bert'] }, { status: 201, statusText: 'Created' });
      await reload();

      expect(field('kc-glossary-editor')).toBeNull();
      expect(notifier.success).toHaveBeenCalledExactlyOnceWith('common.saved');
    });

    it('saves with Enter and cancels with Escape', async () => {
      await create();

      await click(field('kc-glossary-add'));
      await type('kc-glossary-term', 'Heribert');
      field('kc-glossary-term').dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
      await settle(fixture);
      await answer(write('POST'), { id: 'x', term: 'Heribert', mishearings: [] }, { status: 201, statusText: 'Created' });
      await reload();

      await click(field('kc-glossary-add'));
      field('kc-glossary-term').dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
      await settle(fixture);

      expect(field('kc-glossary-editor')).toBeNull();
      http.expectNone((request) => request.method === 'POST');
    });

    it('refuses an empty name without a request', async () => {
      await create();

      await click(field('kc-glossary-add'));
      await type('kc-glossary-term', '   ');
      await click(field('kc-glossary-save'));

      http.expectNone((request) => request.method === 'POST');
      expect(textOf(field('kc-glossary-term-error'))).toBe('Enter a name.');
      expect(field('kc-glossary-term').getAttribute('aria-invalid')).toBe('true');
    });

    it('shows the fields the API names at the fields and keeps the editor open', async () => {
      await create();

      await click(field('kc-glossary-add'));
      await type('kc-glossary-term', 'Gasparoli');
      await click(field('kc-glossary-save'));
      await answer(write('POST'), { errors: { Term: ['x'], Mishearings: ['y'] } }, { status: 400, statusText: 'Bad Request' });

      expect(textOf(field('kc-glossary-term-error'))).toContain('already in the list');
      expect(textOf(field('kc-glossary-mishearings-error'))).toContain('At most 10 mishearings');
      expect(field('kc-glossary-term').getAttribute('aria-describedby')).toBe('kc-glossary-term-error');
      expect(field('kc-glossary-mishearings').getAttribute('aria-describedby')).toBe('kc-glossary-mishearings-hint kc-glossary-mishearings-error');
      expect(field('kc-glossary-editor')).not.toBeNull();
      expect(notifier.success).not.toHaveBeenCalled();
    });

    it('says nothing for an error the app handles itself, shows no toast and keeps the editor open', async () => {
      TestBed.overrideProvider(KC_ERROR_HANDLED_BY_APP, { useValue: handledByTestApp });
      await create();

      await click(field('kc-glossary-add'));
      await type('kc-glossary-term', 'Heribert');
      await click(field('kc-glossary-save'));
      await answer(write('POST'), APP_HANDLED_BODY, APP_HANDLED_STATUS);

      expect(textOf(field('kc-glossary-error'))).toBe('');
      expect(field('kc-glossary-editor')).not.toBeNull();
      expect(notifier.success).not.toHaveBeenCalled();
    });

    it('names a full list for a 409', async () => {
      await create();

      await click(field('kc-glossary-add'));
      await type('kc-glossary-term', 'Heribert');
      await click(field('kc-glossary-save'));
      await answer(write('POST'), null, { status: 409, statusText: 'Conflict' });

      expect(textOf(field('kc-glossary-error'))).toContain('The name list is full');
      expect(field('kc-glossary-editor')).not.toBeNull();
    });
  });

  describe('changing an entry', () => {
    it('opens the editor in the row with the stored values and sends a PUT to its id', async () => {
      await create();

      await click(rows()[0].querySelector('.entry-edit') as HTMLElement);
      expect(rows()[0].querySelector('#kc-glossary-editor')).not.toBeNull();
      expect(field<HTMLInputElement>('kc-glossary-term').value).toBe('Gasparoli');
      expect(field<HTMLInputElement>('kc-glossary-mishearings').value).toBe('Gasparolli, Gaspar Oli');

      typeInto(field<HTMLInputElement>('kc-glossary-mishearings'), 'Gasparolli');
      await settle(fixture);
      await click(field('kc-glossary-save'));

      const put = write('PUT');
      expect(put.request.url).toBe(`${URL}/${ID}`);
      expect(put.request.body).toEqual({ term: 'Gasparoli', mishearings: ['Gasparolli'] });
      await answer(put, null, NO_CONTENT);
      await reload();

      expect(field('kc-glossary-editor')).toBeNull();
    });

    it('closes the editor, names the vanished entry and reloads the list for a 404', async () => {
      await create();

      await click(rows()[1].querySelector('.entry-edit') as HTMLElement);
      await click(field('kc-glossary-save'));
      await answer(write('PUT'), null, { status: 404, statusText: 'Not Found' });
      await reload({ ...LIST, own: [LIST.own[0]] });

      expect(field('kc-glossary-editor')).toBeNull();
      expect(textOf(field('kc-glossary-error'))).toContain('no longer exists');
      expect(rows().length).toBe(1);
    });
  });

  it('does not save on a held Enter that lands in the term field', async () => {
    await create();
    await click(rows()[0].querySelector('.entry-edit') as HTMLElement);

    field('kc-glossary-term').dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', repeat: true, bubbles: true, cancelable: true }));
    await settle(fixture);

    http.expectNone(() => true);
  });

  describe('deleting an entry', () => {
    it('sends a DELETE to its id at once, reloads the list and shows a toast', async () => {
      await create();

      await click(rows()[1].querySelector('.entry-remove') as HTMLElement);

      const remove = write('DELETE');
      expect(remove.request.url).toBe(`${URL}/${OTHER_ID}`);
      await answer(remove, null, NO_CONTENT);
      await reload({ ...LIST, own: [LIST.own[0]] });

      expect(rows().length).toBe(1);
      expect(notifier.success).toHaveBeenCalledExactlyOnceWith('settings.speech.glossary.deleted');
    });

    it('moves the focus to the card heading, never onto the delete button of a neighbour', async () => {
      await create();
      const trash = rows()[1].querySelector('.entry-remove') as HTMLElement;

      trash.focus();
      await click(trash);
      await answer(write('DELETE'), null, NO_CONTENT);
      await reload({ ...LIST, own: [LIST.own[0]] });

      expect(document.activeElement).toBe(field('kc-glossary-title'));
    });

    it('says nothing for a delete the app handles itself, shows no toast and loads nothing again', async () => {
      TestBed.overrideProvider(KC_ERROR_HANDLED_BY_APP, { useValue: handledByTestApp });
      await create();

      await click(rows()[1].querySelector('.entry-remove') as HTMLElement);
      await answer(write('DELETE'), APP_HANDLED_BODY, APP_HANDLED_STATUS);

      http.expectNone(URL);
      expect(rows().length).toBe(2);
      expect(textOf(field('kc-glossary-error'))).toBe('');
      expect(notifier.success).not.toHaveBeenCalled();
    });

    it('names a failed delete for the whole card', async () => {
      await create();

      await click(rows()[0].querySelector('.entry-remove') as HTMLElement);
      write('DELETE').error(new ProgressEvent('error'));
      await settle(fixture);

      expect(textOf(field('kc-glossary-error'))).toContain('TestApp does not answer');
    });
  });

  describe('focus of an opened part', () => {
    it('returns to the plus when the editor of a new entry closes', async () => {
      await create();

      await click(field('kc-glossary-add'));
      await click(field('kc-glossary-cancel'));

      expect(document.activeElement).toBe(field('kc-glossary-add'));
    });

    it('returns to the edit button of the entry when its editor closes', async () => {
      await create();
      const edit = (): HTMLButtonElement => host.querySelectorAll<HTMLButtonElement>('.entry-edit')[1];

      await click(edit());
      await click(field('kc-glossary-cancel'));

      expect(document.activeElement).toBe(edit());
    });
  });


  describe('unsaved input', () => {
    const unsaved = (): boolean => TestBed.inject(KcUnsavedInputService).hasUnsavedInput();

    it('reports the editor only while it differs from what is stored', async () => {
      await create();
      await click(rows()[0].querySelector('.entry-edit') as HTMLElement);
      expect(unsaved()).toBe(false);
      await type('kc-glossary-term', 'Gasparoli X');
      expect(unsaved()).toBe(true);
      await click(field('kc-glossary-cancel'));
      expect(unsaved()).toBe(false);

      await click(field('kc-glossary-add'));
      expect(unsaved()).toBe(false);
      await type('kc-glossary-mishearings', 'x');
      expect(unsaved()).toBe(true);
    });
  });
});
