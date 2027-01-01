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
const ALL = [
  'firstName', 'lastName', 'callName', 'addressForm', 'gender', 'birthYear', 'maritalStatus', 'child', 'street', 'postalCode', 'homeTown', 'country', 'phone',
  'occupation', 'workPlace', 'hobby', 'other',
];

describe('the tabs of KcAboutMeCardComponent', () => {
  let fixture: ComponentFixture<KcAboutMeCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const reads = async (keys: readonly string[] = ALL, stored: Readonly<Record<string, string>> = {}): Promise<void> => {
    http.expectOne({ url: URL, method: 'GET' }).flush({
      changedUtc: null,
      unlinked: [],
      kinds: keys.map((key) => ({
        key,
        maxLength: 60,
        multiple: false,
        labelled: false,
        recipients: ['Planner'],
        rows: key in stored ? [{ id: key, value: stored[key], label: '', origin: 'owner', changedUtc: '2026-03-01T08:00:00Z' }] : [],
      })),
    });
    await settle(fixture);
  };
  const create = async (suggestion: KcAboutMeSuggestion | null = null, keys = ALL): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [KcAboutMeCardComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), kcTestConfig({}), kcTestTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(KcAboutMeCardComponent);
    fixture.componentRef.setInput('suggestion', suggestion);
    host = fixture.nativeElement as HTMLElement;
    document.body.appendChild(host);
    fixture.detectChanges();
    await reads(keys);
  };
  const tabs = (): HTMLButtonElement[] => Array.from(host.querySelectorAll<HTMLButtonElement>('[role="tab"]'));
  const open = (): string[] => tabs().filter((tab) => tab.getAttribute('aria-selected') === 'true').map((tab) => tab.id);
  const field = (key: string): HTMLInputElement => host.querySelector('#kc-about-me-' + key) as HTMLInputElement;
  const fieldsOf = (tab: string): string[] =>
    Array.from(host.querySelectorAll(`#kc-about-me-panel-${tab} .form-control, #kc-about-me-panel-${tab} .form-select`)).map((each) => each.id.replace('kc-about-me-', ''));
  const press = (key: string): void => {
    document.activeElement?.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true }));
    fixture.detectChanges();
  };
  const fail = (status: number): void => http.expectOne({ url: URL, method: 'PUT' }).flush(null, { status, statusText: 'No' });

  afterEach(() => {
    host.remove();
    http.verify();
  });

  it('holds every field on one of three tabs, the person first', async () => {
    await create();

    expect(tabs().map(textOf)).toEqual(['Person', 'Address', 'Work and leisure']);
    expect(open()).toEqual(['kc-about-me-tab-person']);
    expect(fieldsOf('person')).toEqual(['firstName', 'lastName', 'callName', 'addressForm', 'gender', 'birthYear', 'maritalStatus', 'child']);
    expect(fieldsOf('address')).toEqual(['street', 'postalCode', 'homeTown', 'country', 'phone']);
    expect(fieldsOf('work')).toEqual(['occupation', 'workPlace', 'hobby', 'other']);
  });

  it('follows the usual pattern: one tab in the Tab order, names both ways, arrow keys, Home and End', async () => {
    await create();
    expect(tabs().map((tab) => tab.tabIndex)).toEqual([0, -1, -1]);
    for (const tab of tabs()) {
      const panel = host.querySelector('#' + tab.getAttribute('aria-controls'));
      expect(panel?.getAttribute('role')).toBe('tabpanel');
      expect(panel?.getAttribute('aria-labelledby')).toBe(tab.id);
    }

    tabs()[0].focus();
    for (const [key, tab] of [['ArrowLeft', 'work'], ['ArrowRight', 'person'], ['ArrowRight', 'address'], ['End', 'work'], ['Home', 'person']]) {
      press(key);
      expect(open()).toEqual(['kc-about-me-tab-' + tab]);
      expect(document.activeElement?.id).toBe('kc-about-me-tab-' + tab);
    }
  });

  it('shows one panel, one save and keeps what is typed on a change of tab', async () => {
    await create();
    typeInto(field('callName'), 'Mira');
    await settle(fixture);
    tabs()[1].click();
    await settle(fixture);

    const shown = Array.from(host.querySelectorAll('.tab-panel')).filter((panel) => getComputedStyle(panel).visibility !== 'hidden');
    expect(shown.map((panel) => panel.id)).toEqual(['kc-about-me-panel-address']);
    expect(host.querySelectorAll('#kc-about-me-save').length).toBe(1);
    expect(host.querySelector('.tab-panel #kc-about-me-save')).toBeNull();
    expect(field('callName').value).toBe('Mira');
    expect(tabs().map(textOf)[0]).toContain('not saved');
    expect(tabs()[0].querySelector('.tab-mark')?.textContent).toBe('●');

    typeInto(field('country'), 'Nowhereland');
    await settle(fixture);
    host.querySelector<HTMLButtonElement>('#kc-about-me-save')!.click();
    for (const key of ['callName', 'country']) {
      const request = http.expectOne({ url: URL, method: 'PUT' });
      expect(request.request.body.key).toBe(key);
      request.flush(null);
    }
    await reads();
  });

  it('marks a tab with a suggestion by a word and a sign', async () => {
    await create({ hobby: 'Kite flying' }, ALL);

    expect(tabs().map((tab) => tab.querySelector('.tab-mark')?.textContent ?? '')).toEqual(['', '', '?']);
    expect(textOf(tabs()[2])).toContain('(suggestion)');
  });

  it('opens the tab of the field that could not be saved and puts the focus there', async () => {
    await create();
    typeInto(field('country'), 'Nowhereland');
    await settle(fixture);
    host.querySelector<HTMLButtonElement>('#kc-about-me-save')!.click();
    fail(400);
    await settle(fixture);

    expect(open()).toEqual(['kc-about-me-tab-address']);
    expect(document.activeElement).toBe(field('country'));
    expect(field('country').getAttribute('aria-invalid')).toBe('true');
    expect(textOf(tabs()[1])).toContain('(error)');

    typeInto(field('country'), 'Nowhere');
    await settle(fixture);
    expect(field('country').hasAttribute('aria-invalid')).toBe(false);
    expect(textOf(tabs()[1])).toContain('(not saved)');
  });

  it('does not put the error of a later value into the box that says what was saved', async () => {
    await create({ save: true, callName: 'Mira' });
    await reads();
    http.expectOne({ url: URL, method: 'PUT' }).flush(null);
    await reads(ALL, { callName: 'Mira' });
    typeInto(field('country'), '7');
    await settle(fixture);
    host.querySelector<HTMLButtonElement>('#kc-about-me-save')!.click();
    fail(400);
    await settle(fixture);

    expect(textOf(host.querySelector('.suggestion-box')!)).toContain('Saved from the conversation');
    expect(host.querySelector('.suggestion-box .error-text')).toBeNull();
    expect(host.querySelectorAll('.error-text').length).toBe(1);
  });

  it('does the same when the save of the one click fails', async () => {
    await create({ save: true, callName: 'Mira', occupation: 'Lamplighter' });
    await reads();
    http.expectOne({ url: URL, method: 'PUT' }).flush(null);
    fail(500);
    await reads();

    expect(open()).toEqual(['kc-about-me-tab-work']);
    expect(document.activeElement).toBe(field('occupation'));
    expect(textOf(tabs()[2])).toContain('(error)');
  });

  it('needs no tabs for the fields of one', async () => {
    await create(null, ['callName', 'gender']);

    expect(tabs()).toEqual([]);
    expect(host.querySelector('[role="tabpanel"]')).toBeNull();
    expect(fieldsOf('person')).toEqual(['callName', 'gender']);
  });
});
