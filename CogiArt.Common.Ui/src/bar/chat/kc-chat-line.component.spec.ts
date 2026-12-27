// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { KcBarRole } from '../kc-bar-role.constants';
import { KcBarRoleName } from '../kc-bar-role.type';
import { KcChatLineComponent } from './kc-chat-line.component';

const MOMENT = '2026-01-02T03:04:00Z';

@Component({
  imports: [KcChatLineComponent],
  template: `<kc-chat-line [appRole]="appRole()" [roleLabel]="'Speaker'" [own]="own()" [time]="time()" [timeIso]="iso()" [plain]="plain()">
    <p class="said">Hello</p>
    @if (actions()) {
      <button kcChatActions type="button" class="act">Act</button>
    }
  </kc-chat-line>`,
})
class HostComponent {
  readonly appRole = signal<KcBarRoleName>(KcBarRole.CONDUCT);
  readonly own = signal(false);
  readonly time = signal<string | null>(null);
  readonly iso = signal<string | null>(null);
  readonly actions = signal(false);
  readonly plain = signal(false);
}

describe('kc-chat-line', () => {
  function render() {
    const fixture = TestBed.createComponent(HostComponent);
    fixture.detectChanges();
    const line = (fixture.nativeElement as HTMLElement).querySelector('kc-chat-line') as HTMLElement;
    const find = (selector: string) => line.querySelector<HTMLElement>(selector);
    return { fixture, host: fixture.componentInstance, line, find };
  }

  it('shows_the_role_icon_beside_an_answer', () => {
    const { line, find } = render();

    expect(find('.kc-chat-avatar kc-icon-brain')).not.toBeNull();
    expect(find('.kc-chat-avatar fa-icon')).toBeNull();
    expect(line.classList.contains('kc-chat-line-own')).toBe(false);
    expect(line.getAttribute('data-role')).toBe('conduct');
    expect(line.getAttribute('role')).toBeNull();
  });

  it('shows_a_person_beside_an_own_message', () => {
    const { fixture, host, line, find } = render();

    host.own.set(true);
    fixture.detectChanges();

    expect(find('.kc-chat-avatar fa-icon')).not.toBeNull();
    expect(find('.kc-chat-avatar kc-icon-brain')).toBeNull();
    expect(line.classList.contains('kc-chat-line-own')).toBe(true);
  });

  it('hides_the_symbol_from_screen_readers_and_names_the_speaker_in_hidden_text', () => {
    const { find } = render();

    expect(find('.kc-chat-avatar')!.getAttribute('aria-hidden')).toBe('true');
    expect(find('.kc-chat-role.sr-only')!.textContent).toBe('Speaker');
    expect(find('.kc-chat-bubble .said')!.textContent).toBe('Hello');
  });

  it('shows_a_time_only_when_the_app_gives_one', () => {
    const { fixture, host, find } = render();
    expect(find('time')).toBeNull();

    host.time.set('04:04');
    host.iso.set(MOMENT);
    fixture.detectChanges();

    const time = find('.kc-chat-bubble time')!;
    expect(time.textContent).toBe('04:04');
    expect(time.getAttribute('datetime')).toBe(MOMENT);
  });

  it('puts_actions_below_the_bubble_and_leaves_the_slot_empty_without_them', () => {
    const { fixture, host, find } = render();
    expect(find('.kc-chat-actions')!.childElementCount).toBe(0);
    expect(find('.kc-chat-actions')!.textContent).toBe('');

    host.actions.set(true);
    fixture.detectChanges();

    expect(find('.kc-chat-actions .act')).not.toBeNull();
    expect(find('.kc-chat-bubble .act')).toBeNull();
  });

  it('leaves_the_bubble_away_for_plain_content_and_keeps_the_time_below_it', () => {
    const { fixture, host, line, find } = render();

    host.plain.set(true);
    host.time.set('04:04');
    host.iso.set(MOMENT);
    fixture.detectChanges();

    expect(find('.kc-chat-bubble')).toBeNull();
    expect(find('.kc-chat-avatar kc-icon-brain')).not.toBeNull();
    const body = find('.kc-chat-body')!;
    expect(body.querySelector('.said')!.textContent).toBe('Hello');
    expect(body.lastElementChild!.tagName).toBe('TIME');
    expect(line.classList.contains('kc-chat-line-plain')).toBe(true);
  });
});
