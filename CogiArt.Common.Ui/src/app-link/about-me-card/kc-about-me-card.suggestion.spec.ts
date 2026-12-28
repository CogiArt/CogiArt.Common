// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { KcUnsavedInputService } from '../../core/unsaved-input/kc-unsaved-input.service';
import { KcAboutMeSuggestion } from '../../frame/outside/kc-about-me-suggestion.interface';
import { settle, textOf, typeInto } from '../../testing/dom.testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { KcAboutMeCardComponent } from './kc-about-me-card.component';

const URL = '/api/about-me';
const NOT_SAVED = 'Suggestion from the conversation, not saved yet';
const row = (value: string, id: string) => ({ id, value, label: '', origin: 'owner', changedUtc: '2026-03-01T08:00:00Z' });
const kind = (key: string, maxLength: number, rows: unknown[] = []) => ({ key, maxLength, multiple: false, labelled: false, recipients: ['Planner'], rows });
const EMPTY = [
  kind('callName', 12),
  kind('addressForm', 8),
  kind('gender', 8),
  kind('street', 120),
  kind('postalCode', 12),
  kind('homeTown', 60),
  kind('country', 60),
];
const SUGGESTION: KcAboutMeSuggestion = { callName: 'Mira', addressForm: 'informal', homeTown: 'Exampleton', postalCode: '1234' };

describe('KcAboutMeCardComponent with a suggestion', () => {
  let fixture: ComponentFixture<KcAboutMeCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let used: number;

  const create = async (kinds: unknown[] = EMPTY, suggestion: KcAboutMeSuggestion | null = SUGGESTION): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [KcAboutMeCardComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), kcTestConfig({}), kcTestTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(KcAboutMeCardComponent);
    used = 0;
    fixture.componentInstance.suggestionUsed.subscribe(() => used++);
    fixture.componentRef.setInput('suggestion', suggestion);
    host = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    http.expectOne(URL).flush({ kinds, changedUtc: null, unlinked: [] });
    await settle(fixture);
  };

  afterEach(() => http.verify());

  const field = (key: string): HTMLInputElement => host.querySelector('#kc-about-me-' + key) as HTMLInputElement;
  const save = (): HTMLButtonElement => host.querySelector('#kc-about-me-save') as HTMLButtonElement;
  const marked = (key: string): boolean => textOf(field(key).closest('.field') as HTMLElement).includes(NOT_SAVED);

  it('fills the empty fields, marks them as not saved and saves nothing by itself', async () => {
    await create();

    expect(field('callName').value).toBe('Mira');
    expect(field('addressForm').value).toBe('informal');
    expect(field('homeTown').value).toBe('Exampleton');
    expect(field('postalCode').value).toBe('1234');
    expect(field('street').value).toBe('');
    expect(marked('callName')).toBe(true);
    expect(marked('street')).toBe(false);
    expect(field('callName').getAttribute('aria-describedby')).toContain('kc-about-me-callName-suggested');
    expect(save().disabled).toBe(false);
    http.expectNone(URL);
  });

  it('keeps a stored value and says nothing at it', async () => {
    await create([...EMPTY.filter((each) => each.key !== 'callName'), kind('callName', 12, [row('Sam', 'c1')])]);

    expect(field('callName').value).toBe('Sam');
    expect(marked('callName')).toBe(false);
  });

  it('keeps what the person typed, also an emptied field, and does not send it', async () => {
    await create();

    typeInto(field('callName'), '');
    typeInto(field('homeTown'), 'Otherville');
    await settle(fixture);

    expect(field('callName').value).toBe('');
    expect(field('homeTown').value).toBe('Otherville');
    expect(marked('callName')).toBe(false);
    expect(marked('homeTown')).toBe(false);
  });

  it('drops a value longer than the field or outside its choices', async () => {
    await create(EMPTY, { callName: 'A name far too long', gender: 'unknown', addressForm: 'du' });

    expect(field('callName').value).toBe('');
    expect(field('gender').value).toBe('');
    expect(field('addressForm').value).toBe('');
    expect(save().disabled).toBe(true);
  });

  it('does not hold the page: a suggestion alone is no unsaved input', async () => {
    await create();

    expect(TestBed.inject(KcUnsavedInputService).state()).toBeNull();

    typeInto(field('country'), 'Nowhereland');
    await settle(fixture);

    expect(TestBed.inject(KcUnsavedInputService).state()).not.toBeNull();
  });

  it('saves the suggested values only on the button and forgets the suggestion', async () => {
    await create();

    save().click();
    const sent: unknown[] = [];
    for (let index = 0; index < 4; index++) {
      const request = http.expectOne(URL);
      sent.push(request.request.body);
      request.flush(null);
    }
    http.expectOne(URL).flush({ kinds: EMPTY, changedUtc: null, unlinked: [] });
    await settle(fixture);

    expect(sent).toEqual([
      { key: 'callName', value: 'Mira' },
      { key: 'addressForm', value: 'informal' },
      { key: 'postalCode', value: '1234' },
      { key: 'homeTown', value: 'Exampleton' },
    ]);
    expect(used).toBe(1);
    expect(field('callName').value).toBe('');
    expect(save().disabled).toBe(true);
  });

  it('forgets the suggestion when everything is deleted', async () => {
    await create([...EMPTY.filter((each) => each.key !== 'country'), kind('country', 60, [row('Nowhereland', 'c1')])]);
    vi.spyOn(TestBed.inject(NgbModal), 'open').mockReturnValue({ componentInstance: { configure: () => undefined }, result: Promise.resolve() } as unknown as NgbModalRef);

    (host.querySelector('#kc-about-me-delete-all') as HTMLButtonElement).click();
    await settle(fixture);
    http.expectOne(URL).flush(null);
    http.expectOne(URL).flush({ kinds: EMPTY, changedUtc: null, unlinked: [] });
    await settle(fixture);

    expect(used).toBe(1);
    expect(field('callName').value).toBe('');
  });

  it('says that the conversation is gone and fills nothing', async () => {
    await create(EMPTY, { gone: true });

    expect(textOf(host)).toContain('The conversation is no longer there');
    expect(field('callName').value).toBe('');
    expect(save().disabled).toBe(true);
  });

  it('shows neither marks nor note without a suggestion', async () => {
    await create(EMPTY, null);

    expect(textOf(host)).not.toContain(NOT_SAVED);
    expect(textOf(host)).not.toContain('The conversation is no longer there');
  });
});
