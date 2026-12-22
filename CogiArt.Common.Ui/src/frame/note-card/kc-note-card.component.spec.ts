// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { KcNoteCardComponent } from './kc-note-card.component';

@Component({
  imports: [KcNoteCardComponent],
  template: `
    <kc-note-card heading="First">
      <span kcNoteCardIcon>icon</span>
      <span kcNoteCardMeta>meta</span>
      <button kcNoteCardCommands type="button">command</button>
      <span kcNoteCardBadges>badge</span>
      <p class="content">body</p>
      <a kcNoteCardFoot href="https://example.org">open</a>
    </kc-note-card>
    <kc-note-card heading="Second"><p>only body</p></kc-note-card>
  `,
})
class HostComponent {}

describe('KcNoteCardComponent', () => {
  const cards = (): HTMLElement[] => {
    const fixture = TestBed.createComponent(HostComponent);
    fixture.detectChanges();
    return Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('article'));
  };

  it('is an article named by its own level-2 heading, with a different id per card', () => {
    const [first, second] = cards();

    expect(first.querySelector('h2')?.textContent?.trim()).toBe('First');
    expect(first.getAttribute('aria-labelledby')).toBe(first.querySelector('h2')?.id);
    expect(second.getAttribute('aria-labelledby')).not.toBe(first.getAttribute('aria-labelledby'));
  });

  it('puts every projected part in its place', () => {
    const [card] = cards();

    expect(card.querySelector('.note-icon [kcNoteCardIcon]')).not.toBeNull();
    expect(card.querySelector('.note-meta [kcNoteCardMeta]')).not.toBeNull();
    expect(card.querySelector('.note-commands [kcNoteCardCommands]')).not.toBeNull();
    expect(card.querySelector('.note-badges [kcNoteCardBadges]')).not.toBeNull();
    expect(card.querySelector('.note-body .content')).not.toBeNull();
    expect(card.querySelector('.note-foot [kcNoteCardFoot]')).not.toBeNull();
  });

  it('leaves the unused places empty, so the stylesheet can hide them', () => {
    const [, card] = cards();

    for (const part of ['.note-icon', '.note-meta', '.note-commands', '.note-badges', '.note-foot']) {
      expect(card.querySelector(part)?.childElementCount, part).toBe(0);
      expect(card.querySelector(part)?.textContent, part).toBe('');
    }
  });
});
