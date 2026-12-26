// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { KcSettingsCardComponent } from './kc-settings-card.component';

@Component({
  imports: [KcSettingsCardComponent],
  template: `
    <kc-settings-card heading="Accounts"><button kcSettingsCardCommands type="button">add</button><p class="content">body</p></kc-settings-card>
    <kc-settings-card heading="Fetch"><p>body</p></kc-settings-card>
  `,
})
class HostComponent {}

describe('KcSettingsCardComponent', () => {
  const cards = (): HTMLElement[] => {
    const fixture = TestBed.createComponent(HostComponent);
    fixture.detectChanges();
    return Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('section'));
  };

  it('has the structure of the library cards: head with a level-3 heading, line, body', () => {
    const [card] = cards();

    expect(card.classList).toContain('card');
    expect(card.querySelector('.card-head > h3.container-header')?.textContent?.trim()).toBe('Accounts');
    expect(card.querySelector('.card-head + .container-line')).not.toBeNull();
    expect(card.querySelector('.card-body .content')).not.toBeNull();
  });

  it('keeps a hidden title for screen readers, still naming the card', () => {
    const fixture = TestBed.createComponent(KcSettingsCardComponent);
    fixture.componentRef.setInput('heading', 'Tasks');
    fixture.componentRef.setInput('headingHidden', true);
    fixture.detectChanges();
    const heading = (fixture.nativeElement as HTMLElement).querySelector('h3');

    expect(heading?.classList).toContain('visually-hidden');
    expect((fixture.nativeElement as HTMLElement).querySelector('section')?.getAttribute('aria-labelledby')).toBe(heading?.id);
  });

  it('puts the commands into the head', () => {
    expect(cards()[0].querySelector('.card-head [kcSettingsCardCommands]')).not.toBeNull();
  });

  it('is named by its heading, with a different id per card', () => {
    const [first, second] = cards();

    expect(first.getAttribute('aria-labelledby')).toBe(first.querySelector('h3')?.id);
    expect(second.getAttribute('aria-labelledby')).not.toBe(first.getAttribute('aria-labelledby'));
  });
});
