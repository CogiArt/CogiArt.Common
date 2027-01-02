// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { KcAboutMeSuggestion } from '../../frame/outside/kc-about-me-suggestion.interface';
import { settle, textOf, typeInto } from '../../testing/dom.testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { KcAboutMeCardComponent } from './kc-about-me-card.component';

const URL = '/api/about-me';
const SAVED = 'Saved from the conversation:';
const UNDONE = 'Undone.';
const NOT_SAVED = 'Not saved yet';
const OPTIONAL = 'Empty fields are optional.';
const SURE_ONLY = 'Only what was understood for certain in the conversation is entered.';
const KINDS: readonly (readonly [string, number, boolean])[] = [
  ['firstName', 60, false],
  ['lastName', 60, false],
  ['callName', 40, false],
  ['addressForm', 8, false],
  ['street', 120, false],
  ['postalCode', 12, false],
  ['homeTown', 60, false],
  ['country', 60, false],
  ['hobby', 60, true],
];
const STREET_UNCLEAR = 'I did not understand the street';
const ADDRESS_HELD = 'The address from the conversation is not saved';
const ADDRESS = { street: 'Musterweg 7', postalCode: '1234', homeTown: 'Exampleton', country: 'Nowhereland' };

type Stored = Readonly<Record<string, string>>;

describe('KcAboutMeCardComponent with a suggestion the person clicked to save', () => {
  let fixture: ComponentFixture<KcAboutMeCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let used: number;

  const view = (stored: Stored = {}, recipients = ['Planner'], labels: Stored = {}) => ({
    changedUtc: null,
    unlinked: [],
    kinds: KINDS.map(([key, maxLength, multiple]) => ({
      key,
      maxLength,
      multiple,
      labelled: false,
      recipients,
      rows: key in stored ? [{ id: multiple ? 'row-1' : key, value: stored[key], label: labels[key] ?? '', origin: 'owner', changedUtc: '2026-03-01T08:00:00Z' }] : [],
    })),
  });
  const reads = async (stored: Stored = {}): Promise<void> => {
    http.expectOne({ url: URL, method: 'GET' }).flush(view(stored));
    await settle(fixture);
  };
  const saves = (failAt = Infinity, status = 500): unknown[] => {
    const sent: unknown[] = [];
    for (let [request] = http.match({ url: URL, method: 'PUT' }); request; [request] = http.match({ url: URL, method: 'PUT' })) {
      if (sent.length === failAt) {
        request.flush(null, { status, statusText: 'No' });
        break;
      }
      sent.push(request.request.body);
      request.flush(null);
    }
    return sent;
  };
  const create = async (suggestion: KcAboutMeSuggestion | null, stored: Stored = {}): Promise<void> => {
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
    await reads(stored);
  };
  const field = (key: string): HTMLInputElement => host.querySelector('#kc-about-me-' + key) as HTMLInputElement;
  const box = (): string => textOf(host.querySelector('.suggestion-box') ?? document.createElement('p'));
  const undo = (): HTMLButtonElement | null => host.querySelector('#kc-about-me-suggestion-undo');

  afterEach(() => http.verify());

  it('saves the empty fields without another click and names what the server confirmed', async () => {
    await create({ save: true, callName: 'Mira', hobby: 'Kite flying' });
    await reads();
    expect(box()).not.toContain(SAVED);
    expect(saves()).toEqual([{ key: 'callName', value: 'Mira' }, { key: 'hobby', value: 'Kite flying' }]);
    await reads({ callName: 'Mira', hobby: 'Kite flying' });

    expect(box()).toContain(`${SAVED} Call me, Hobbies and interests.`);
    expect(textOf(host)).not.toContain(NOT_SAVED);
    expect(textOf(host)).not.toContain('not saved yet');
    expect(field('callName').value).toBe('Mira');
    expect(undo()).not.toBeNull();
  });

  it('saves nothing by itself without the mark of the click', async () => {
    await create({ callName: 'Mira' });

    http.expectNone(URL);
    expect(box()).toContain(NOT_SAVED);
  });

  it('asks the server again first: a value stored meanwhile stays', async () => {
    await create(null);
    fixture.componentRef.setInput('suggestion', { save: true, callName: 'Mira', homeTown: 'Exampleton' });
    await settle(fixture);
    await reads({ callName: 'Sam' });

    expect(saves()).toEqual([{ key: 'homeTown', value: 'Exampleton' }]);
    await reads({ callName: 'Sam', homeTown: 'Exampleton' });
    expect(field('callName').value).toBe('Sam');
    expect(box()).toContain(`${SAVED} Home town.`);
  });

  it('leaves what the person is typing alone', async () => {
    await create(null);
    typeInto(field('callName'), 'Sam');
    fixture.componentRef.setInput('suggestion', { save: true, callName: 'Mira', homeTown: 'Exampleton' });
    await settle(fixture);
    await reads();
    expect(saves()).toEqual([{ key: 'homeTown', value: 'Exampleton' }]);
    await reads({ homeTown: 'Exampleton' });

    expect(field('callName').value).toBe('Sam');
  });

  it('says what is saved and what is not when it stops midway, and saves the rest on the button', async () => {
    await create({ save: true, callName: 'Mira', homeTown: 'Exampleton' });
    await reads();
    expect(saves(1)).toHaveLength(1);
    await settle(fixture);
    await reads({ callName: 'Mira' });

    expect(box()).toContain(`${SAVED} Call me.`);
    expect(box()).toContain('Taken from the conversation: Home town. Not saved yet.');
    expect(box()).toContain('the connection is missing');
    (host.querySelector('#kc-about-me-suggestion-save') as HTMLButtonElement).click();
    await reads({ callName: 'Mira' });
    expect(saves()).toEqual([{ key: 'homeTown', value: 'Exampleton' }]);
    await reads({ callName: 'Mira', homeTown: 'Exampleton' });
  });

  it('offers no undo any more once the rest of the suggestion is saved too, because it would take back only a part', async () => {
    await create({ save: true, callName: 'Mira', homeTown: 'Exampleton' });
    await reads();
    saves(1);
    await settle(fixture);
    await reads({ callName: 'Mira' });
    expect(undo()).not.toBeNull();
    (host.querySelector('#kc-about-me-suggestion-save') as HTMLButtonElement).click();
    await reads({ callName: 'Mira' });
    saves();
    await reads({ callName: 'Mira', homeTown: 'Exampleton' });

    expect(undo()).toBeNull();
  });

  it('offers no undo any more when only a part of the rest could be saved', async () => {
    await create({ save: true, firstName: 'Mira', lastName: 'Muster', callName: 'Mimi' });
    await reads();
    saves(1);
    await settle(fixture);
    await reads({ firstName: 'Mira' });
    (host.querySelector('#kc-about-me-suggestion-save') as HTMLButtonElement).click();
    saves(1);
    await settle(fixture);
    await reads({ firstName: 'Mira', lastName: 'Muster' });

    expect(undo()).toBeNull();
    expect(box()).toContain('Call me');
  });

  it('keeps the undo of the click when the person saves only something of their own', async () => {
    await create({ save: true, callName: 'Mira' });
    await reads();
    saves();
    await reads({ callName: 'Mira' });
    typeInto(field('lastName'), 'Muster');
    await settle(fixture);
    (host.querySelector('#kc-about-me-save') as HTMLButtonElement).click();
    expect(saves()).toEqual([{ key: 'lastName', value: 'Muster' }]);
    await reads({ callName: 'Mira', lastName: 'Muster' });

    expect(undo()).not.toBeNull();
  });

  it('never says saved when nothing was confirmed, and does not try again by itself', async () => {
    await create({ save: true, callName: 'Mira' });
    await reads();
    saves(0);
    await settle(fixture);

    expect(box()).not.toContain(SAVED);
    expect(box()).toContain(NOT_SAVED);
    expect(undo()).toBeNull();
    http.expectNone(URL);
  });

  it('keeps the suggestion when the stored details cannot be read before saving', async () => {
    await create({ save: true, callName: 'Mira' });
    http.expectOne({ url: URL, method: 'GET' }).flush(null, { status: 500, statusText: 'Server Error' });
    await settle(fixture);

    http.expectNone(URL);
    expect(box()).toContain(NOT_SAVED);
  });

  it('calls a confirmed value saved also when it cannot be read back', async () => {
    await create({ save: true, callName: 'Mira' });
    await reads();
    saves();
    http.expectOne({ url: URL, method: 'GET' }).flush(null, { status: 500, statusText: 'Server Error' });
    await settle(fixture);

    expect(box()).toContain(SAVED);
    expect(box()).not.toContain(NOT_SAVED);
    expect(field('callName').value).toBe('Mira');
    expect(textOf(host)).not.toContain('not saved yet');
  });

  it.each(['street', 'postalCode', 'homeTown', 'country'])('saves no part of an address by itself when another %s is stored', async (key) => {
    const stored = { [key]: key === 'postalCode' ? '9876' : 'Otherwise' };
    await create({ save: true, callName: 'Mira', ...ADDRESS }, stored);
    await reads(stored);

    expect(saves()).toEqual([{ key: 'callName', value: 'Mira' }]);
    await reads({ ...stored, callName: 'Mira' });
    expect(['street', 'postalCode', 'homeTown', 'country'].map((part) => field(part).value).filter((value) => value !== '')).toEqual([stored[key]]);
    expect(box()).toContain(`${SAVED} Call me.`);
    expect(box()).toContain(ADDRESS_HELD);
    expect(box()).not.toContain(NOT_SAVED);
  });

  it('brings no part of a held address into a field and says only that', async () => {
    const stored = { postalCode: '9999' };
    await create({ save: true, street: 'Mustergasse 12', homeTown: 'Beispielwil' }, stored);
    await reads(stored);

    expect(saves()).toEqual([]);
    await reads(stored);
    expect([field('street').value, field('postalCode').value, field('homeTown').value]).toEqual(['', '9999', '']);
    expect(textOf(host.querySelector('.suggestion-box [role="status"]'))).toBe(
      'The address from the conversation is not saved, because other address details are already here.',
    );
    expect(host.querySelector('#kc-about-me-suggestion-save')).toBeNull();
  });

  it('saves a pastime again that was deleted elsewhere while the card stood open', async () => {
    await create({ save: true, hobby: 'Kite flying' }, { hobby: 'Kite flying' });
    await reads();

    expect(saves()).toEqual([{ key: 'hobby', value: 'Kite flying' }]);
    await reads({ hobby: 'Kite flying' });
    expect(box()).toContain(`${SAVED} Hobbies and interests.`);
  });

  it('keeps a pastime that was deleted elsewhere as a suggestion when only its save fails', async () => {
    await create({ save: true, callName: 'Mira', hobby: 'Kite flying' }, { hobby: 'Kite flying' });
    await reads();
    expect(saves(1)).toEqual([{ key: 'callName', value: 'Mira' }]);
    await reads({ callName: 'Mira' });

    expect(field('hobby').value).toBe('Kite flying');
    expect(textOf(host)).toContain(NOT_SAVED);
  });

  it('looks again before it saves a suggested address, and leaves it out where another part came along elsewhere', async () => {
    await create({ callName: 'Mira', postalCode: '1234', homeTown: 'Exampleton' });
    expect(field('homeTown').value).toBe('Exampleton');
    (host.querySelector('#kc-about-me-save') as HTMLButtonElement).click();
    await reads({ street: 'Old Lane 1' });

    expect(saves()).toEqual([{ key: 'callName', value: 'Mira' }]);
    await reads({ street: 'Old Lane 1', callName: 'Mira' });
    expect([field('street').value, field('postalCode').value, field('homeTown').value]).toEqual(['Old Lane 1', '', '']);
    expect(box()).toContain(ADDRESS_HELD);
  });

  it.each([
    ['saved on the click', {}, 1, { street: 'Musterweg 7' }],
    ['stored before', { street: 'Musterweg 7' }, 1, { street: 'Musterweg 7', postalCode: '1234' }],
  ])('saves the rest of an address on the button beside a part of the same one that was %s', async (_, before, failAt, there) => {
    await create({ save: true, ...ADDRESS }, before);
    await reads(before);
    saves(failAt);
    await settle(fixture);
    await reads(there);
    (host.querySelector('#kc-about-me-save') as HTMLButtonElement).click();
    await reads(there);

    expect(saves()).toEqual(Object.entries(ADDRESS).filter(([key]) => !(key in there)).map(([key, value]) => ({ key, value })));
    await reads(ADDRESS);
    expect(box()).not.toContain(ADDRESS_HELD);
    expect(field('homeTown').value).toBe('Exampleton');
  });

  it('marks no field as wrong when the look before the save fails', async () => {
    await create({ callName: 'Mira', homeTown: 'Exampleton' });
    (host.querySelector('#kc-about-me-save') as HTMLButtonElement).click();
    http.expectOne({ url: URL, method: 'GET' }).flush(null, { status: 500, statusText: 'No' });
    await settle(fixture);

    expect(textOf(host)).toContain('the connection is missing');
    expect(textOf(host)).not.toContain('(error)');
    expect(field('homeTown').value).toBe('Exampleton');
  });

  it('saves the suggested rest beside a part the person typed', async () => {
    await create({ ...ADDRESS });
    typeInto(field('street'), 'Musterweg 9');
    await settle(fixture);
    (host.querySelector('#kc-about-me-save') as HTMLButtonElement).click();
    await reads();

    expect(saves()).toEqual([
      { key: 'street', value: 'Musterweg 9' },
      { key: 'postalCode', value: '1234' },
      { key: 'homeTown', value: 'Exampleton' },
      { key: 'country', value: 'Nowhereland' },
    ]);
    await reads({ ...ADDRESS, street: 'Musterweg 9' });
    expect(box()).not.toContain(ADDRESS_HELD);
  });

  it('saves what the person typed into the address without another look', async () => {
    await create({ ...ADDRESS }, { street: 'Old Lane 1' });
    typeInto(field('homeTown'), 'Elsewhere');
    await settle(fixture);
    (host.querySelector('#kc-about-me-save') as HTMLButtonElement).click();

    expect(saves()).toEqual([{ key: 'homeTown', value: 'Elsewhere' }]);
    await reads({ street: 'Old Lane 1', homeTown: 'Elsewhere' });
  });

  it('suggests no part of an address beside another stored one without the click either', async () => {
    await create({ callName: 'Mira', street: 'Mustergasse 12', homeTown: 'Beispielwil' }, { postalCode: '9999' });

    expect([field('callName').value, field('street').value, field('postalCode').value, field('homeTown').value]).toEqual(['Mira', '', '9999', '']);
    expect(box()).toContain(ADDRESS_HELD);
  });

  it('suggests the rest of the same address without the click', async () => {
    await create({ ...ADDRESS }, { homeTown: 'exampleton' });

    expect([field('street').value, field('postalCode').value]).toEqual(['Musterweg 7', '1234']);
    expect(box()).not.toContain(ADDRESS_HELD);
  });

  it('asks for a street that was not understood, beside a town or postal code alone', async () => {
    await create({ save: true, homeTown: 'Exampleton', streetUnclear: true });
    await reads();
    expect(saves()).toEqual([{ key: 'homeTown', value: 'Exampleton' }]);
    await reads({ homeTown: 'Exampleton' });
    expect(box()).toContain(STREET_UNCLEAR);

    typeInto(field('street'), 'Musterweg 7');
    await settle(fixture);
    expect(box()).not.toContain(STREET_UNCLEAR);
  });

  it.each([
    [{ save: true, homeTown: 'Exampleton' }, {}],
    [{ save: true, callName: 'Mira', streetUnclear: true }, {}],
    [{ save: true, homeTown: 'Exampleton', streetUnclear: true }, { street: 'Old Lane 1', homeTown: 'Exampleton' }],
  ])('does not ask for a street nobody named, without a place or where one stands', async (suggestion, stored) => {
    await create(suggestion, stored);
    await reads(stored);
    saves();
    await reads(stored);

    expect(box()).not.toContain(STREET_UNCLEAR);
  });

  it('saves and undoes first and last name like the other fields', async () => {
    await create({ save: true, firstName: 'Mira', lastName: 'Muster' });
    await reads();
    expect(saves()).toEqual([{ key: 'firstName', value: 'Mira' }, { key: 'lastName', value: 'Muster' }]);
    await reads({ firstName: 'Mira', lastName: 'Muster' });
    expect(box()).toContain(`${SAVED} First name, Last name.`);

    undo()!.click();
    await reads({ firstName: 'Mira', lastName: 'Muster' });
    expect(saves()).toEqual([{ key: 'firstName', value: '' }, { key: 'lastName', value: '' }]);
    await reads();
    expect(field('lastName').value).toBe('');
  });

  it('says that the address was left out where another town is stored, also when only the town came along', async () => {
    const stored = { homeTown: 'Otherville' };
    await create({ save: true, callName: 'Mira', homeTown: 'Exampleton' }, stored);
    await reads(stored);
    expect(saves()).toEqual([{ key: 'callName', value: 'Mira' }]);
    await reads({ ...stored, callName: 'Mira' });

    expect(box()).toContain(`${SAVED} Call me.`);
    expect(box()).toContain(ADDRESS_HELD);
    undo()!.click();
    await reads({ ...stored, callName: 'Mira' });
    saves();
    await reads(stored);
    expect(box()).not.toContain(ADDRESS_HELD);
  });

  it('says nothing of an address the conversation does not name or that stands here already', async () => {
    await create({ save: true, callName: 'Mira', homeTown: 'exampleton' }, { street: 'Old Lane 1', homeTown: 'Exampleton' });
    await reads({ street: 'Old Lane 1', homeTown: 'Exampleton' });
    saves();
    await reads({ street: 'Old Lane 1', homeTown: 'Exampleton', callName: 'Mira' });

    expect(box()).toContain(`${SAVED} Call me.`);
    expect(box()).not.toContain(ADDRESS_HELD);
  });

  it('saves the rest of an address whose stored part is the same', async () => {
    await create({ save: true, ...ADDRESS }, { homeTown: 'exampleton' });
    await reads({ homeTown: 'exampleton' });

    expect(saves()).toEqual([
      { key: 'street', value: 'Musterweg 7' },
      { key: 'postalCode', value: '1234' },
      { key: 'country', value: 'Nowhereland' },
    ]);
    await reads({ ...ADDRESS, homeTown: 'exampleton' });
  });

  it('saves no part of an address beside a stored street the conversation does not name', async () => {
    const said = { postalCode: '1234', homeTown: 'Exampleton' };
    await create({ save: true, ...said }, { street: 'Old Lane 1' });
    await reads({ street: 'Old Lane 1' });

    expect(saves()).toEqual([]);
    await reads({ street: 'Old Lane 1' });
    expect(field('homeTown').value).toBe('');
    expect(box()).toContain(ADDRESS_HELD);
    expect(box()).not.toContain(NOT_SAVED);
  });

  it('holds the whole address back for a part that is too long', async () => {
    await create({ save: true, ...ADDRESS, postalCode: '1234567890123' });
    await reads();

    expect(saves()).toEqual([]);
    await reads();
  });

  it('lets neither a stored country nor a street nobody named hold an address back', async () => {
    await create({ save: true, postalCode: '1234', homeTown: 'Exampleton' }, { country: 'Nowhereland' });
    await reads({ country: 'Nowhereland' });

    expect(saves()).toEqual([{ key: 'postalCode', value: '1234' }, { key: 'homeTown', value: 'Exampleton' }]);
    await reads({ country: 'Nowhereland', postalCode: '1234', homeTown: 'Exampleton' });
  });

  it('follows a click once: neither this card nor another one saves it again, also after the value was removed', async () => {
    const suggestion = { save: true, callName: 'Mira' };
    await create(suggestion);
    await reads();
    saves();
    await reads({ callName: 'Mira' });
    typeInto(field('callName'), '');
    await settle(fixture);
    (host.querySelector('#kc-about-me-save') as HTMLButtonElement).click();
    expect(saves()).toEqual([{ key: 'callName', value: '' }]);
    await reads();
    expect(field('callName').value).toBe('');

    fixture.destroy();
    fixture = TestBed.createComponent(KcAboutMeCardComponent);
    fixture.componentRef.setInput('suggestion', suggestion);
    host = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    await reads();
    http.expectNone(URL);
    expect(field('callName').value).toBe('');
  });

  it('keeps what is typed into a field while that field is being saved', async () => {
    await create({ save: true, callName: 'Mira', homeTown: 'Exampleton' });
    await reads();
    typeInto(field('callName'), 'Sam');
    expect(saves()).toHaveLength(2);
    await reads({ callName: 'Mira', homeTown: 'Exampleton' });

    expect(field('callName').value).toBe('Sam');
    expect(field('homeTown').value).toBe('Exampleton');
    expect((host.querySelector('#kc-about-me-save') as HTMLButtonElement).disabled).toBe(false);
  });

  it('keeps the report and the undo of the first click when a second one brings nothing new', async () => {
    await create({ save: true, callName: 'Mira' });
    await reads();
    saves();
    await reads({ callName: 'Mira' });
    fixture.componentRef.setInput('suggestion', { save: true, callName: 'Mira' });
    await settle(fixture);
    await reads({ callName: 'Mira' });
    expect(saves()).toEqual([]);
    await reads({ callName: 'Mira' });

    expect(box()).toBe(`${SAVED} Call me. Undo`);
  });

  it('calls a refused value refused, not unreachable', async () => {
    await create({ save: true, callName: 'Mira', homeTown: 'Exampleton' });
    await reads();
    saves(1, 400);
    await settle(fixture);
    await reads({ callName: 'Mira' });

    expect(box()).toContain(`${SAVED} Call me.`);
    expect(box()).toContain('Check the values');
    expect(box()).not.toContain('the connection is missing');
  });

  it('saves no detail the card does not show', async () => {
    await create({ save: true, callName: 'Mira' });
    http.expectOne({ url: URL, method: 'GET' }).flush(view({}, []));
    await settle(fixture);

    http.expectNone({ url: URL, method: 'PUT' });
    await reads();
  });

  describe('undone', () => {
    const saved = async (): Promise<void> => {
      await create({ save: true, callName: 'Mira', homeTown: 'Exampleton', hobby: 'Kite flying' });
      await reads();
      saves();
      await reads({ callName: 'Mira', homeTown: 'Exampleton', hobby: 'Kite flying' });
      undo()!.click();
    };

    it('deletes exactly what was saved and still stands there, and offers it no more', async () => {
      await saved();
      await reads({ callName: 'Sam', homeTown: 'Exampleton', hobby: 'Kite flying' });
      expect(saves()).toEqual([{ key: 'homeTown', value: '' }, { key: 'hobby', value: '', id: 'row-1' }]);
      await reads({ callName: 'Sam' });

      expect(box()).toContain(UNDONE);
      expect(box()).not.toContain(SAVED);
      expect(undo()).toBeNull();
      expect(field('homeTown').value).toBe('');
      expect(field('hobby').value).toBe('');
      expect(used).toBe(1);
    });

    it('leaves a row whose label was changed since', async () => {
      await saved();
      http.expectOne({ url: URL, method: 'GET' }).flush(view({ homeTown: 'Exampleton', hobby: 'Kite flying' }, ['Planner'], { hobby: 'Summer' }));
      await settle(fixture);

      expect(saves()).toEqual([{ key: 'homeTown', value: '' }]);
      await reads({ hobby: 'Kite flying' });
    });

    it('stays possible when it did not work', async () => {
      await saved();
      await reads({ callName: 'Mira', homeTown: 'Exampleton', hobby: 'Kite flying' });
      expect(saves(1)).toHaveLength(1);
      await settle(fixture);
      await reads({ homeTown: 'Exampleton', hobby: 'Kite flying' });

      expect(box()).not.toContain(UNDONE);
      expect(undo()!.disabled).toBe(false);
      undo()!.click();
      await reads({ homeTown: 'Exampleton', hobby: 'Kite flying' });
      expect(saves()).toHaveLength(2);
      await reads();
      expect(box()).toContain(UNDONE);
    });
  });

  describe('the word on empty fields', () => {
    it('is only that they are optional without a conversation', async () => {
      await create(null);

      expect(textOf(host)).toContain(OPTIONAL);
      expect(textOf(host)).not.toContain(SURE_ONLY);
    });

    it('also says what is entered when something came from a conversation', async () => {
      await create({ callName: 'Mira' });

      expect(textOf(host)).toContain(`${OPTIONAL} ${SURE_ONLY}`);
    });

    it('does not say so when the conversation brought nothing', async () => {
      await create({ callName: 'Mira' }, { callName: 'Sam' });

      expect(textOf(host)).not.toContain(SURE_ONLY);
    });
  });
});
