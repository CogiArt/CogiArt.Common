// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ComponentFixture, TestBed } from '@angular/core/testing';
import { settle, typeInto } from '../../../testing/dom.testing';
import { kcTestTranslation, useEnglish } from '../../../testing/kc-translation.testing';
import { KcListSearchComponent } from './kc-list-search.component';

describe('KcListSearchComponent', () => {
  let fixture: ComponentFixture<KcListSearchComponent>;
  let host: HTMLElement;
  let terms: string[];

  const field = (): HTMLInputElement => host.querySelector('input[type="search"]') as HTMLInputElement;
  const button = (): HTMLButtonElement => host.querySelector('button') as HTMLButtonElement;

  beforeEach(async () => {
    TestBed.configureTestingModule({ imports: [KcListSearchComponent], providers: [kcTestTranslation()] });
    useEnglish();
    fixture = TestBed.createComponent(KcListSearchComponent);
    fixture.componentRef.setInput('inputId', 'kc-test-search');
    terms = [];
    fixture.componentInstance.termChange.subscribe((term) => terms.push(term));
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  });

  it('joins the input and the filled magnifier button in one input group, the button last', () => {
    const group = host.querySelector('.list-search') as HTMLElement;
    expect(group.classList).toContain('input-group');
    expect(group.classList).toContain('container-search');
    expect(group.getAttribute('role')).toBe('search');
    expect(Array.from(group.children)).toEqual([field(), button()]);
    expect(field().classList).toContain('form-control');
    expect(button().classList).toContain('container-search-button');
    expect(button().classList).not.toContain('icon-command');
    expect(button().type).toBe('button');
    expect(button().querySelector('fa-icon')?.getAttribute('aria-hidden')).toBe('true');
  });

  it('keeps the id, the placeholder and the accessible names', () => {
    expect(field().id).toBe('kc-test-search');
    expect(field().placeholder).toBe('Enter name');
    expect(field().getAttribute('aria-label')).toBe('Filter the list by name');
    expect(button().getAttribute('aria-label')).toBe('Search');
    expect(button().getAttribute('title')).toBe('Search');
  });

  it('filters live while typing, trimmed', () => {
    typeInto(field(), '  llama ');
    expect(terms).toEqual(['llama']);
  });

  it('applies the term on Enter', () => {
    field().value = 'groq';
    field().dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    expect(terms).toEqual(['groq']);
  });

  it('applies the term on the button', () => {
    field().value = ' mistral';
    button().click();
    expect(terms).toEqual(['mistral']);
  });

  it('emits the empty term when the field is cleared, so the whole list shows again', () => {
    typeInto(field(), 'x');
    typeInto(field(), '');
    expect(terms).toEqual(['x', '']);
  });
});
