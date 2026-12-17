// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { KcUsernameHintComponent } from './kc-username-hint.component';

describe('KcUsernameHintComponent', () => {
  const render = async (identity: string): Promise<HTMLInputElement> => {
    TestBed.configureTestingModule({ imports: [KcUsernameHintComponent] });
    const fixture = TestBed.createComponent(KcUsernameHintComponent);
    fixture.componentRef.setInput('identity', identity);
    fixture.detectChanges();
    await fixture.whenStable();
    return (fixture.nativeElement as HTMLElement).querySelector('input') as HTMLInputElement;
  };

  it('renders one read-only text field the password manager can use as user name, out of reach for keyboard and screen reader', async () => {
    const field = await render('api-key:openai');

    expect(field.type).toBe('text');
    expect(field.readOnly).toBe(true);
    expect(field.getAttribute('autocomplete')).toBe('username');
    expect(field.getAttribute('tabindex')).toBe('-1');
    expect(field.getAttribute('aria-hidden')).toBe('true');
    expect(field.getAttribute('name')).toBe('username');
    expect(field.classList.contains('visually-hidden')).toBe(true);
  });

  it('shows the identity it is given, so a secret field of one purpose never carries another name', async () => {
    const field = await render('api-key:deepseek');

    expect(field.value).toBe('api-key:deepseek');
  });
});
