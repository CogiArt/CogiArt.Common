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
const TAKEN = 'Taken from the conversation:';
const NOTHING = 'Nothing was taken over from the conversation. What is already here stays unchanged.';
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
  const notice = (): HTMLElement | null => host.querySelector('.suggestion-box');
  const noticeSave = (): HTMLButtonElement | null => host.querySelector('#kc-about-me-suggestion-save');
  const answerSaves = async (count: number, kinds: unknown[]): Promise<unknown[]> => {
    const sent: unknown[] = [];
    for (let index = 0; index < count; index++) {
      const request = http.expectOne(URL);
      sent.push(request.request.body);
      request.flush(null);
    }
    http.expectOne(URL).flush({ kinds, changedUtc: null, unlinked: [] });
    await settle(fixture);
    return sent;
  };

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

  it('says at the top of the card which fields were taken over and that nothing is saved yet', async () => {
    await create();

    const text = textOf(notice()!.querySelector('[role="status"]') as HTMLElement);
    expect(text).toContain(`${TAKEN} Call me, Informal or formal address, Postal code, Home town.`);
    expect(text).toContain('Not saved yet.');
    expect(host.querySelector('.card-body')!.firstElementChild!.contains(notice())).toBe(true);
    expect(noticeSave()!.disabled).toBe(false);
    http.expectNone(URL);
  });

  it('saves from the box as from the button below, takes the box away and puts the focus on the heading', async () => {
    await create();
    document.body.appendChild(host);

    noticeSave()!.click();
    const sent = await answerSaves(4, EMPTY);

    expect(sent).toEqual([
      { key: 'callName', value: 'Mira' },
      { key: 'addressForm', value: 'informal' },
      { key: 'postalCode', value: '1234' },
      { key: 'homeTown', value: 'Exampleton' },
    ]);
    expect(used).toBe(1);
    expect(notice()).toBeNull();
    expect(document.activeElement).toBe(host.querySelector('#kc-about-me-title'));
    host.remove();
  });

  it('shows the box again when the same suggestion comes once more', async () => {
    await create();
    save().click();
    await answerSaves(4, EMPTY);
    expect(notice()).toBeNull();

    fixture.componentRef.setInput('suggestion', null);
    await settle(fixture);
    fixture.componentRef.setInput('suggestion', SUGGESTION);
    await settle(fixture);

    expect(textOf(notice()!)).toContain(TAKEN);
  });

  it('says that nothing was taken over where the stored details already fill every field', async () => {
    await create([...EMPTY.filter((each) => each.key !== 'callName'), kind('callName', 12, [row('Sam', 'c1')])], { callName: 'Mira' });

    expect(textOf(notice()!)).toContain(NOTHING);
    expect(noticeSave()).toBeNull();
  });

  it('names only the fields still suggested, and takes the box away once the person has typed over all of them', async () => {
    await create(EMPTY, { callName: 'Mira', homeTown: 'Exampleton' });

    typeInto(field('callName'), 'Sam');
    await settle(fixture);
    expect(textOf(notice()!)).toContain(`${TAKEN} Home town.`);

    typeInto(field('homeTown'), 'Otherville');
    await settle(fixture);
    expect(notice()).toBeNull();
    expect(textOf(host)).not.toContain(NOTHING);
  });

  it('says why a save from the box did not work, in the box', async () => {
    await create(EMPTY, { callName: 'Mira' });

    noticeSave()!.click();
    http.expectOne(URL).flush(null, { status: 500, statusText: 'Server Error' });
    await settle(fixture);

    expect(textOf(notice()!)).toContain('Not saved');
  });

  it('has no box without a suggestion or when the conversation is gone', async () => {
    await create(EMPTY, { gone: true });
    expect(notice()).toBeNull();
    expect(textOf(host)).not.toContain(NOTHING);

    fixture.componentRef.setInput('suggestion', null);
    await settle(fixture);
    expect(notice()).toBeNull();
    expect(textOf(host)).not.toContain(NOTHING);
  });

  describe('for work and for kinds with several rows', () => {
    const several = (key: string, maxLength: number, rows: unknown[] = []) => ({ ...kind(key, maxLength, rows), multiple: true });
    const rowKinds = (hobbies: unknown[] = [], interests: unknown[] = []) => [
      kind('workPlace', 60),
      kind('occupation', 120),
      several('hobby', 60, hobbies),
      several('interest', 60, interests),
    ];
    const WISH: KcAboutMeSuggestion = { workPlace: 'Sampleville', occupation: 'Lamplighter', hobby: 'Kite flying', interest: 'Old maps' };
    const removeFirst = (key: string): void => (host.querySelector('#kc-about-me-' + key + '-0-remove') as HTMLButtonElement).click();

    it('fills work fields and the empty open row of a kind with nothing stored, marked and not saved', async () => {
      await create(rowKinds(), WISH);

      expect(field('workPlace').value).toBe('Sampleville');
      expect(field('occupation').value).toBe('Lamplighter');
      expect(field('hobby').value).toBe('Kite flying');
      expect(field('interest').value).toBe('Old maps');
      expect(marked('hobby')).toBe(true);
      expect(marked('interest')).toBe(true);
      expect(field('hobby').getAttribute('aria-describedby')).toContain('kc-about-me-hobby-suggested');
      expect(textOf(notice()!)).toContain(`${TAKEN} Work place (town only), Occupation, Hobbies, Interests.`);
      expect(TestBed.inject(KcUnsavedInputService).state()).toBeNull();
      http.expectNone(URL);
    });

    it('offers no row where one of that kind is stored', async () => {
      await create(rowKinds([row('Chess', 'h1')]), WISH);

      expect(field('hobby-0').value).toBe('Chess');
      expect(field('hobby').value).toBe('');
      expect(marked('hobby-0')).toBe(false);
      expect(field('interest').value).toBe('Old maps');
    });

    it('never offers a phone or a child', async () => {
      const smuggled = { phone: '000 000', child: 'unknown' } as unknown as KcAboutMeSuggestion;
      await create([{ ...several('phone', 40), labelled: true }, several('child', 7)], smuggled);

      expect(field('phone').value).toBe('');
      expect(field('child').value).toBe('');
      expect(save().disabled).toBe(true);
    });

    it('does not offer the same again in the new empty row after a save', async () => {
      await create(rowKinds(), WISH);

      save().click();
      const stored = rowKinds([row('Kite flying', 'h1')], [row('Old maps', 'i1')]);
      const sent = await answerSaves(4, stored);

      expect(sent).toEqual([
        { key: 'workPlace', value: 'Sampleville' },
        { key: 'occupation', value: 'Lamplighter' },
        { key: 'hobby', value: 'Kite flying' },
        { key: 'interest', value: 'Old maps' },
      ]);
      fixture.componentRef.setInput('suggestion', null);
      await settle(fixture);
      fixture.componentRef.setInput('suggestion', { ...WISH });
      await settle(fixture);
      expect(field('hobby').value).toBe('');
      expect(field('interest').value).toBe('');
    });

    const stopAfterHobby = async (): Promise<void> => {
      await create(rowKinds(), { hobby: 'Kite flying', interest: 'Old maps' });
      save().click();
      http.expectOne(URL).flush(null);
      http.expectOne(URL).flush(null, { status: 500, statusText: 'Server Error' });
      http.expectOne(URL).flush({ kinds: rowKinds([row('Kite flying', 'h1')]), changedUtc: null, unlinked: [] });
      await settle(fixture);
    };

    it('offers only what is still missing after a save that stopped midway', async () => {
      await stopAfterHobby();

      expect(field('hobby').value).toBe('');
      expect(field('interest').value).toBe('Old maps');
      expect(marked('interest')).toBe(true);
      save().click();
      expect(await answerSaves(1, rowKinds([row('Kite flying', 'h1')], [row('Old maps', 'i1')]))).toEqual([
        { key: 'interest', value: 'Old maps' },
      ]);
    });

    it('does not bring a stored row back as a suggestion once the person removes it', async () => {
      await stopAfterHobby();

      removeFirst('hobby');
      await answerSaves(1, rowKinds());

      expect(field('hobby').value).toBe('');
      expect(marked('hobby')).toBe(false);
      expect(marked('interest')).toBe(true);
    });
  });
});
