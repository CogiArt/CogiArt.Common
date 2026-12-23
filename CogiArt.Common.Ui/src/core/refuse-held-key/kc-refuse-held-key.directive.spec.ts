// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { KcRefuseHeldKeyDirective } from './kc-refuse-held-key.directive';
import { pressEnter, pressSpace, releaseSpace } from './press-keys.testing';

@Component({
  imports: [KcRefuseHeldKeyDirective],
  template: `
    <button type="button" id="outside">outside</button>
    <div kcRefuseHeldKey>
      <button type="button" id="cancel" (click)="clicks.push('cancel')">cancel</button>
      <button type="button" id="allow" (click)="clicks.push('allow')">allow</button>
      <input id="code" (keydown.enter)="clicks.push('submit')" />
      <textarea id="text"></textarea>
    </div>
    <button type="button" id="alone" kcRefuseHeldKey (click)="clicks.push('alone')">alone</button>
  `,
})
class HostComponent {
  readonly clicks: string[] = [];
}

describe('kcRefuseHeldKey', () => {
  let fixture: ComponentFixture<HostComponent>;

  beforeEach(() => {
    fixture = TestBed.createComponent(HostComponent);
    fixture.detectChanges();
  });

  const element = (id: string) => (fixture.nativeElement as HTMLElement).querySelector('#' + id) as HTMLElement;
  const clicks = () => fixture.componentInstance.clicks;

  it('lets a fresh Enter and a fresh Space activate', () => {
    pressEnter(element('allow'));
    pressSpace(element('allow'));
    releaseSpace(element('allow'));

    expect(clicks()).toEqual(['allow', 'allow']);
  });

  it.each(['allow', 'alone'])('refuses a held Enter that reaches %s', (id) => {
    expect(pressEnter(element(id), true)).toBe(false);
    expect(clicks()).toEqual([]);
  });

  it.each(['outside', 'cancel'])('does not activate on a Space release when the key went down on %s', (from) => {
    pressSpace(element(from));
    releaseSpace(element('allow'));

    expect(clicks()).toEqual([]);
  });

  it('does not activate after a Space that only repeats on the button', () => {
    pressSpace(element('allow'), true);
    releaseSpace(element('allow'));

    expect(clicks()).toEqual([]);
  });

  it('uses a Space press only once', () => {
    pressSpace(element('allow'));
    releaseSpace(element('allow'));
    releaseSpace(element('allow'));

    expect(clicks()).toEqual(['allow']);
  });

  it('keeps a held Enter in a field from reaching the field, so nothing is submitted', () => {
    pressEnter(element('code'), true);
    expect(clicks()).toEqual([]);

    pressEnter(element('code'));
    expect(clicks()).toEqual(['submit']);
  });

  it('leaves held keys alone where they only type', () => {
    expect(pressEnter(element('text'), true)).toBe(true);
    expect(pressSpace(element('code'), true)).toBe(true);
  });
});
