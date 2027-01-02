// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { settle, textOf, typeInto } from '../../testing/dom.testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { KcAboutMeCardComponent } from './kc-about-me-card.component';
import de from '../i18n/de.json';

const URL = '/api/about-me';
const row = (value: string, id = value, label = '') => ({ id, value, label, origin: 'owner', changedUtc: '2026-03-01T08:00:00Z' });
const kind = (key: string, maxLength: number, rows: unknown[] = [], recipients = ['Writer', 'Planner']) => ({
  key,
  maxLength,
  multiple: ['child', 'hobby', 'phone'].includes(key),
  labelled: key === 'phone',
  recipients,
  rows,
});
const ALL = [
  kind('callName', 40, [row('Sam', 'callName')]),
  kind('addressForm', 8),
  kind('gender', 8),
  kind('street', 120),
  kind('postalCode', 12),
  kind('homeTown', 60, [row('Exampleton', 'homeTown')]),
  kind('country', 60),
  kind('phone', 40, [row('+00 123', 'p1', 'mobile')]),
  kind('occupation', 120),
  kind('hobby', 60, [row('chess', 'h1'), row('rowing', 'h2')]),
  kind('other', 200, [row('note', 'other')], []),
  kind('later', 10, [row('unknown kind', 'later')]),
];

describe('KcAboutMeCardComponent', () => {
  let fixture: ComponentFixture<KcAboutMeCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const create = async (kinds: unknown[] | null = ALL, notes: string[] = [], changedUtc: string | null = null, unlinked: string[] = []): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [KcAboutMeCardComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), kcTestConfig({}), kcTestTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(KcAboutMeCardComponent);
    fixture.componentRef.setInput('notes', notes);
    host = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    const request = http.expectOne(URL);
    if (kinds === null) {
      request.flush('', { status: 404, statusText: 'Not Found' });
    } else {
      request.flush({ kinds, changedUtc, unlinked });
    }
    await settle(fixture);
  };

  afterEach(() => http.verify());

  const control = <T extends HTMLElement>(key: string): T => host.querySelector('#kc-about-me-' + key) as T;
  const save = (): HTMLButtonElement => host.querySelector('#kc-about-me-save') as HTMLButtonElement;

  it('shows the known kinds with their rows and limits and leaves a later one out', async () => {
    await create();

    expect(control<HTMLInputElement>('callName').value).toBe('Sam');
    expect(control<HTMLInputElement>('callName').maxLength).toBe(40);
    expect(control<HTMLInputElement>('hobby-1').value).toBe('rowing');
    expect(control<HTMLInputElement>('hobby').value).toBe('');
    expect(control<HTMLInputElement>('phone-0-label').value).toBe('mobile');
    expect(control('later')).toBeNull();
    expect(control('salutation')).toBeNull();
    expect(save().disabled).toBe(true);
  });

  it('shows the address as one group and says that sensitive matters do not belong here', async () => {
    await create();

    const group = host.querySelector('[role="group"]') as HTMLElement;
    expect(textOf(group.querySelector('.group-title'))).toBe('Address');
    expect(Array.from(group.querySelectorAll('.line > input'), (input) => input.id)).toEqual(
      ['street', 'postalCode', 'homeTown', 'country'].map((key) => 'kc-about-me-' + key),
    );
    expect(textOf(host)).toContain('do not belong here');
  });

  it('says at every field, before it, which apps get it', async () => {
    await create();

    const order = Array.from(host.querySelectorAll('.field')[0].children, (child) => child.tagName);
    expect(order).toEqual(['LABEL', 'P', 'DIV']);
    expect(textOf(host.querySelector('#kc-about-me-callName-for'))).toBe('For: Writer and Planner');
    expect(textOf(host.querySelector('#kc-about-me-other-for'))).toBe('No app receives this detail.');
    expect(textOf(host.querySelector('#kc-about-me-addressForm-for'))).toBe('For: Writer and Planner');
    expect(control('callName').getAttribute('aria-describedby')).toBe('kc-about-me-callName-for');
  });

  it('says when the details were last changed, and nothing while they never were', async () => {
    await create(ALL, [], '2026-03-01T08:00:00Z');

    expect(textOf(host.querySelector('.changed'))).toContain('Last changed on');
    expect(textOf(host.querySelector('.changed'))).toContain('2026');
  });

  it('offers no choice of the address form beside the fixed two and none', async () => {
    await create();

    const options = Array.from(control<HTMLSelectElement>('addressForm').options).map((option) => option.value);
    expect(options).toEqual(['', 'informal', 'formal']);
    expect(Array.from(control<HTMLSelectElement>('gender').options, (option) => option.value)).toEqual(['', 'female', 'male', 'diverse']);
  });

  it('says that deleting changes no earlier answer and shows the notes of the app', async () => {
    await create(ALL, ['app-link.about-me.title']);

    expect(textOf(host)).toContain('does not change earlier answers');
    expect(textOf(host)).toContain('AI provider');
    expect(host.querySelectorAll('.app-note')).toHaveLength(1);
  });

  it('says that year of birth, marital status and children do not go to the AI while no app is named for them', async () => {
    await create([...ALL, kind('birthYear', 4, [], []), kind('maritalStatus', 16, [], []), kind('child', 8, [], [])]);

    expect(control('birthYear')).toBeNull();
    expect(textOf(host.querySelector('.after-yes'))).toBe('Year of birth, marital status and children do not go to the AI.');
    expect(de['app-link.about-me.note-after-yes']).toBe('Geburtsjahr, Zivilstand und Kinder gehen nicht an die KI.');
  });

  it('drops that sentence once an app is named for one of them', async () => {
    await create([...ALL, kind('birthYear', 4), kind('maritalStatus', 16, [], []), kind('child', 8, [], [])]);

    expect(host.querySelector('.after-yes')).toBeNull();
  });

  const nextPut = async (): Promise<unknown> => {
    const request = http.expectOne((each) => each.method === 'PUT' && each.url === URL);
    request.flush(null, { status: 204, statusText: 'No Content' });
    await settle(fixture);
    return request.request.body;
  };

  it('saves only what was changed, with the row id where there are several and an emptied field sent empty', async () => {
    await create();
    typeInto(control<HTMLInputElement>('homeTown'), '');
    typeInto(control<HTMLInputElement>('hobby-0'), 'go');
    typeInto(control<HTMLInputElement>('hobby'), 'sailing');
    typeInto(control<HTMLInputElement>('phone-0-label'), 'private');
    await settle(fixture);

    save().click();
    await settle(fixture);

    expect(await nextPut()).toEqual({ key: 'homeTown', value: '' });
    expect(await nextPut()).toEqual({ key: 'phone', value: '+00 123', id: 'p1', label: 'private' });
    expect(await nextPut()).toEqual({ key: 'hobby', value: 'go', id: 'h1' });
    expect(await nextPut()).toEqual({ key: 'hobby', value: 'sailing' });
    http.expectOne(URL).flush({ kinds: ALL });
    await settle(fixture);
  });

  it('keeps what is typed while a save is on its way, in the same field and in another one, as not saved', async () => {
    await create();
    typeInto(control<HTMLInputElement>('callName'), 'Mira');
    await settle(fixture);
    save().click();
    typeInto(control<HTMLInputElement>('callName'), 'Mirabel');
    typeInto(control<HTMLInputElement>('occupation'), 'Lamplighter');
    http.expectOne({ method: 'PUT', url: URL }).flush(null);
    http.expectOne({ method: 'GET', url: URL }).flush({ kinds: [kind('callName', 40, [row('Mira', 'callName')]), ...ALL.slice(1)], changedUtc: null, unlinked: [] });
    await settle(fixture);

    expect(control<HTMLInputElement>('callName').value).toBe('Mirabel');
    expect(control<HTMLInputElement>('occupation').value).toBe('Lamplighter');
    save().click();
    const first = http.expectOne({ method: 'PUT', url: URL });
    expect(first.request.body).toEqual({ key: 'callName', value: 'Mirabel' });
    first.flush(null);
    const second = http.expectOne({ method: 'PUT', url: URL });
    expect(second.request.body).toEqual({ key: 'occupation', value: 'Lamplighter' });
    second.flush(null);
    http.expectOne({ method: 'GET', url: URL }).flush({ kinds: ALL, changedUtc: null, unlinked: [] });
    await settle(fixture);
    expect(save().disabled).toBe(true);
  });

  const saveWhileTyping = async (sent: string, later: string): Promise<void> => {
    await create();
    document.body.append(host);
    const open = control<HTMLInputElement>('hobby');
    open.focus();
    typeInto(open, sent);
    await settle(fixture);
    save().click();
    typeInto(open, later);
    http.expectOne({ method: 'PUT', url: URL }).flush(null);
    const kinds = ALL.map((each) => (each.key === 'hobby' ? kind('hobby', 60, [row('chess', 'h1'), row('rowing', 'h2'), row('read', 'h3')]) : each));
    http.expectOne({ method: 'GET', url: URL }).flush({ kinds, changedUtc: null, unlinked: [] });
    await settle(fixture);
  };

  it('keeps one row where the person goes on typing in the open one while it is being saved', async () => {
    await saveWhileTyping('read', 'reading');

    expect(control<HTMLInputElement>('hobby-2').value).toBe('reading');
    expect(control<HTMLInputElement>('hobby').value).toBe('');
    expect(document.activeElement?.id).toBe('kc-about-me-hobby-2');
    save().click();
    const again = http.expectOne({ method: 'PUT', url: URL });
    expect(again.request.body).toEqual({ key: 'hobby', value: 'reading', id: 'h3' });
    again.flush(null);
    http.expectOne({ method: 'GET', url: URL }).flush({ kinds: ALL, changedUtc: null, unlinked: [] });
    await settle(fixture);
    host.remove();
  });

  const READ_BACK = ALL.map((each) => (each.key === 'hobby' ? kind('hobby', 60, [row('chess', 'h1'), row('rowing', 'h2'), row('read', 'h3')]) : each));
  const startSave = async (): Promise<void> => {
    await create();
    typeInto(control<HTMLInputElement>('hobby'), 'read');
    await settle(fixture);
    save().click();
    http.expectOne({ method: 'PUT', url: URL }).flush(null);
    await settle(fixture);
  };
  const continues = async (): Promise<void> => {
    const again = http.expectOne({ method: 'PUT', url: URL });
    expect(again.request.body).toEqual({ key: 'hobby', value: 'reading', id: 'h3' });
    again.flush(null);
    http.expectOne({ method: 'GET', url: URL }).flush({ kinds: ALL, changedUtc: null, unlinked: [] });
    await settle(fixture);
  };

  it('keeps the saved text in the open row until it is read back, and a save asked for meanwhile waits for the id', async () => {
    await startSave();
    expect(control<HTMLInputElement>('hobby').value).toBe('read');
    typeInto(control<HTMLInputElement>('hobby'), 'reading');
    await settle(fixture);
    save().click();
    http.expectNone({ method: 'PUT', url: URL });
    http.expectOne({ method: 'GET', url: URL }).flush({ kinds: READ_BACK, changedUtc: null, unlinked: [] });
    await settle(fixture);

    await continues();
  });

  it('reads the new row again before it saves on, and says so while that does not work', async () => {
    await startSave();
    http.expectOne({ method: 'GET', url: URL }).flush(null, { status: 503, statusText: 'no' });
    typeInto(control<HTMLInputElement>('hobby'), 'reading');
    await settle(fixture);
    save().click();
    http.expectOne({ method: 'GET', url: URL }).flush(null, { status: 503, statusText: 'no' });
    await settle(fixture);
    expect(textOf(host.querySelector('.field-error'))).toContain('connection is missing');

    save().click();
    http.expectOne({ method: 'GET', url: URL }).flush({ kinds: READ_BACK, changedUtc: null, unlinked: [] });
    await settle(fixture);
    await continues();
  });

  it('takes another text in the open row as a new one', async () => {
    await saveWhileTyping('read', 'sailing');

    expect(control<HTMLInputElement>('hobby-2').value).toBe('read');
    expect(control<HTMLInputElement>('hobby').value).toBe('sailing');
    host.remove();
  });

  it('keeps what is typed into a stored field while the same save breaks off at a later one', async () => {
    await create();
    typeInto(control<HTMLInputElement>('callName'), 'Mira');
    typeInto(control<HTMLInputElement>('occupation'), 'Lamplighter');
    await settle(fixture);
    save().click();
    http.expectOne({ method: 'PUT', url: URL }).flush(null);
    typeInto(control<HTMLInputElement>('callName'), 'Mirabel');
    http.expectOne({ method: 'PUT', url: URL }).flush(null, { status: 400, statusText: 'Bad Request' });
    http.expectOne({ method: 'GET', url: URL }).flush({ kinds: [kind('callName', 40, [row('Mira', 'callName')]), ...ALL.slice(1)], changedUtc: null, unlinked: [] });
    await settle(fixture);

    expect(control<HTMLInputElement>('callName').value).toBe('Mirabel');
    expect(control<HTMLInputElement>('occupation').value).toBe('Lamplighter');
  });

  it('removes one row on its own and keeps what is typed elsewhere', async () => {
    await create();
    typeInto(control<HTMLInputElement>('occupation'), 'Baker');
    await settle(fixture);

    (control<HTMLButtonElement>('hobby-0-remove')).click();
    await settle(fixture);

    expect(await nextPut()).toEqual({ key: 'hobby', id: 'h1', value: '' });
    http.expectOne(URL).flush({ kinds: ALL });
    await settle(fixture);
    expect(control<HTMLInputElement>('occupation').value).toBe('Baker');
  });

  it('keeps what was typed and says why when a value is refused, without repeating it', async () => {
    await create();
    typeInto(control<HTMLInputElement>('homeTown'), 'Marker 12');
    await settle(fixture);

    save().click();
    await settle(fixture);
    http.expectOne((request) => request.method === 'PUT').flush({}, { status: 400, statusText: 'Bad Request' });
    await settle(fixture);

    expect(control<HTMLInputElement>('homeTown').value).toBe('Marker 12');
    expect(textOf(host.querySelector('.field-error'))).not.toBe('');
    expect(textOf(host.querySelector('.field-error'))).not.toContain('Marker');
  });

  it('says which app gets a detail only to replace it, and no longer that nobody gets it', async () => {
    await create([{ ...kind('callName', 40, [], ['Writer']), maskRecipients: ['Planner'] }, { ...kind('homeTown', 60, [], []), maskRecipients: ['Planner'] }, { ...kind('occupation', 120, [], ['Writer']), maskRecipients: [] }]);

    const line = (key: string): string => textOf(host.querySelector(`#kc-about-me-${key}-for`));
    expect(line('callName')).toContain('Writer');
    expect(host.querySelector('#kc-about-me-callName-for .mask-only')?.textContent).toContain('Planner');
    expect(line('homeTown')).toContain('Planner');
    expect(line('homeTown')).not.toContain('No app');
    expect(host.querySelector('#kc-about-me-occupation-for .mask-only')).toBeNull();
  });

  it('deletes everything after the question was answered with yes', async () => {
    await create();
    const answer = Promise.resolve();
    vi.spyOn(TestBed.inject(NgbModal), 'open').mockReturnValue({
      componentInstance: { configure: () => undefined },
      result: answer,
      dismiss: () => undefined,
    } as unknown as NgbModalRef);

    (host.querySelector('#kc-about-me-delete-all') as HTMLButtonElement).click();
    await answer;
    await settle(fixture);

    http.expectOne((request) => request.method === 'DELETE' && request.url === URL).flush(null);
    await settle(fixture);
    http.expectOne(URL).flush({ kinds: ALL.map((each) => ({ ...(each as object), rows: [] })) });
    await settle(fixture);
    expect(control<HTMLInputElement>('callName').value).toBe('');
  });

  const UNREAD = [
    kind('callName', 40, [], []),
    kind('homeTown', 60, [], ['Planner']),
    kind('street', 120, [row('Invented Lane', 'street')], []),
    kind('postalCode', 12, [], []),
    kind('hobby', 60, [], []),
  ];

  it('hides a field no app reads and nothing is stored in, and the address hint with the postal code', async () => {
    await create(UNREAD);

    expect(control('callName')).toBeNull();
    expect(control('hobby')).toBeNull();
    expect(control('postalCode')).toBeNull();
    expect(control('homeTown')).not.toBeNull();
    expect(host.querySelector('.group-hint')).toBeNull();
  });

  it('keeps a hidden kind with a stored value visible, says no app gets it, and lets it be deleted', async () => {
    await create(UNREAD);
    expect(control<HTMLInputElement>('street').value).toBe('Invented Lane');
    expect(textOf(host.querySelector('#kc-about-me-street-for'))).toBe('No app receives this detail.');

    typeInto(control<HTMLInputElement>('street'), '');
    await settle(fixture);
    save().click();
    await settle(fixture);

    expect(await nextPut()).toEqual({ key: 'street', value: '' });
    http.expectOne(URL).flush({ kinds: UNREAD.map((each) => ({ ...each, rows: [] })) });
    await settle(fixture);
    expect(control('street')).toBeNull();
  });

  it('shows a field again as soon as the server names an app for it', async () => {
    await create(UNREAD.map((each) => ({ ...each, recipients: ['Planner'] })));

    for (const key of ['callName', 'homeTown', 'street', 'postalCode', 'hobby']) {
      expect(control(key)).not.toBeNull();
    }
    expect(host.querySelector('.group-hint')).not.toBeNull();
  });

  it('shows two sentences and folds everything else away', async () => {
    await create(ALL, ['app.note'], '2026-03-01T08:00:00Z');

    const visible = Array.from(host.querySelectorAll('.card-body > p'), (p) => p.className);
    expect(visible).toEqual(['intro']);
    const toggle = host.querySelector<HTMLButtonElement>('#kc-about-me-more-toggle')!;
    expect(toggle.getAttribute('aria-expanded')).toBe('false');
    expect(host.querySelector<HTMLElement>('.explanation-more')!.hidden).toBe(true);
    expect(textOf(host.querySelector('.explanation-more'))).toContain('app.note');
    expect(textOf(host.querySelector('.explanation-more'))).toContain('do not belong here');
  });

  it('names the apps without a noted connection once at the top and not at the fields', async () => {
    await create(ALL, [], null, ['Planner']);

    const later = host.querySelectorAll('.later');
    expect(later.length).toBe(1);
    expect(textOf(later[0])).toContain('Planner');
    expect(textOf(later[0])).not.toContain('Writer');
    expect(textOf(host.querySelector('#kc-about-me-callName-for'))).toBe('For: Writer and Planner');
  });

  it('says that the connection is missing, not that the values are wrong, when a save does not arrive', async () => {
    await create();
    typeInto(control<HTMLInputElement>('homeTown'), 'Otherton');
    await settle(fixture);

    save().click();
    await settle(fixture);
    http.expectOne((request) => request.method === 'PUT').flush(null, { status: 503, statusText: 'no' });
    await settle(fixture);

    expect(textOf(host.querySelector('.field-error'))).toContain('connection is missing');
  });

  it('does not create again what was saved before a save broke off, and keeps the rest typed', async () => {
    await create();
    typeInto(control<HTMLInputElement>('hobby'), 'sailing');
    typeInto(control<HTMLTextAreaElement>('other'), 'changed');
    await settle(fixture);

    save().click();
    await settle(fixture);
    expect(await nextPut()).toEqual({ key: 'hobby', value: 'sailing' });
    http.expectOne((request) => request.method === 'PUT').flush(null, { status: 503, statusText: 'no' });
    await settle(fixture);
    const hobbies = [row('chess', 'h1'), row('rowing', 'h2'), row('sailing', 'h3')];
    http.expectOne(URL).flush({ kinds: ALL.map((each) => (each.key === 'hobby' ? { ...each, rows: hobbies } : each)) });
    await settle(fixture);

    expect(control<HTMLInputElement>('hobby-2').value).toBe('sailing');
    expect(control<HTMLInputElement>('hobby').value).toBe('');
    expect(control<HTMLTextAreaElement>('other').value).toBe('changed');
    expect(textOf(host.querySelector('.field-error'))).toContain('connection is missing');

    save().click();
    await settle(fixture);
    expect(await nextPut()).toEqual({ key: 'other', value: 'changed' });
    http.expectOne(URL).flush({ kinds: ALL });
    await settle(fixture);
  });

  it('keeps the stored input on screen and unsent while the house cannot be read after a save broke off', async () => {
    await create();
    typeInto(control<HTMLInputElement>('hobby'), 'sailing');
    typeInto(control<HTMLTextAreaElement>('other'), 'changed');
    await settle(fixture);

    save().click();
    await settle(fixture);
    expect(await nextPut()).toEqual({ key: 'hobby', value: 'sailing' });
    http.expectOne((request) => request.method === 'PUT').flush(null, { status: 503, statusText: 'no' });
    await settle(fixture);
    http.expectOne(URL).flush(null, { status: 503, statusText: 'no' });
    await settle(fixture);

    expect(control<HTMLInputElement>('hobby').value).toBe('sailing');

    save().click();
    await settle(fixture);
    expect(await nextPut()).toEqual({ key: 'other', value: 'changed' });
    http.expectOne(URL).flush({ kinds: ALL });
    await settle(fixture);
  });

  it('puts the postal code and the town side by side, the postal code first', async () => {
    await create();

    const code = control('postalCode').closest('.field') as HTMLElement;
    const town = control('homeTown').closest('.field') as HTMLElement;
    expect(code.classList).toContain('field-postalCode');
    expect(town.classList).toContain('field-homeTown');
    expect(code.nextElementSibling).toBe(town);
    expect(code.parentElement!.classList).toContain('code-beside-town');
  });

  it('leaves the town alone in its line where no postal code is shown', async () => {
    await create(ALL.filter((each) => each.key !== 'postalCode'));

    expect(host.querySelector('.code-beside-town')).toBeNull();
  });

  it('shows nothing at a house that has no such details yet', async () => {
    await create(null);

    expect(host.querySelector('.card')).toBeNull();
  });
});
