// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { settle, textOf, typeInto } from '../../testing/dom.testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { KcAboutMeCardComponent } from './kc-about-me-card.component';

const URL = '/api/about-me';
const field = (key: string, maxLength: number, value = '', recipients = ['Writer', 'Planner']) => ({ key, maxLength, value, recipients });
const ALL = [
  field('addressForm', 8),
  field('callName', 40, 'Sam'),
  field('salutation', 40),
  field('occupation', 120),
  field('homeTown', 60, 'Exampleton'),
  field('interests', 300),
  field('notes', 1000, '', []),
];

describe('KcAboutMeCardComponent', () => {
  let fixture: ComponentFixture<KcAboutMeCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const create = async (fields: unknown[] | null = ALL, notes: string[] = [], changedUtc: string | null = null): Promise<void> => {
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
    if (fields === null) {
      request.flush('', { status: 404, statusText: 'Not Found' });
    } else {
      request.flush({ fields, changedUtc });
    }
    await settle(fixture);
  };

  afterEach(() => http.verify());

  const control = <T extends HTMLElement>(key: string): T => host.querySelector('#kc-about-me-' + key) as T;
  const save = (): HTMLButtonElement => host.querySelector('#kc-about-me-save') as HTMLButtonElement;

  it('shows every field with its value and its limit, and no gender field', async () => {
    await create();

    expect(control<HTMLInputElement>('callName').value).toBe('Sam');
    expect(control<HTMLInputElement>('callName').maxLength).toBe(40);
    expect(control<HTMLTextAreaElement>('notes').maxLength).toBe(1000);
    expect(control('gender')).toBeNull();
    expect(save().disabled).toBe(true);
  });

  it('says at every field, before it, which apps get it', async () => {
    await create();

    const order = Array.from(host.querySelectorAll('.field')[1].children, (child) => child.tagName);
    expect(order).toEqual(['LABEL', 'P', 'INPUT']);
    expect(textOf(host.querySelector('#kc-about-me-callName-for'))).toBe('Goes to: Writer and Planner');
    expect(textOf(host.querySelector('#kc-about-me-notes-for'))).toBe('No app receives this detail.');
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
  });

  it('says that deleting changes no earlier answer and shows the notes of the app', async () => {
    await create(ALL, ['app-link.about-me.title']);

    expect(textOf(host)).toContain('does not change earlier answers');
    expect(textOf(host)).toContain('AI provider');
    expect(host.querySelectorAll('.app-note')).toHaveLength(1);
  });

  it('saves only what was changed, and an emptied field is sent empty', async () => {
    await create();
    typeInto(control<HTMLInputElement>('occupation'), 'Baker');
    typeInto(control<HTMLInputElement>('homeTown'), '');
    await settle(fixture);

    save().click();
    await settle(fixture);

    const first = http.expectOne((request) => request.method === 'PUT' && request.url === URL);
    expect(first.request.body).toEqual({ key: 'occupation', value: 'Baker' });
    first.flush(null, { status: 204, statusText: 'No Content' });
    await settle(fixture);
    const second = http.expectOne((request) => request.method === 'PUT');
    expect(second.request.body).toEqual({ key: 'homeTown', value: '' });
    second.flush(null, { status: 204, statusText: 'No Content' });
    await settle(fixture);
    http.expectOne(URL).flush({ fields: ALL });
    await settle(fixture);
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
    http.expectOne(URL).flush({ fields: ALL.map((each) => ({ ...each, value: '' })) });
    await settle(fixture);
    expect(control<HTMLInputElement>('callName').value).toBe('');
  });

  it('shows nothing at a house that has no such details yet', async () => {
    await create(null);

    expect(host.querySelector('.card')).toBeNull();
  });
});
