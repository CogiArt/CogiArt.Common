// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { KcPageTitleComponent } from './kc-page-title.component';

@Component({
  imports: [KcPageTitleComponent],
  template: `<kc-page-title heading="Settings" headingId="settings-title"><button kcPageTitleCommands type="button">x</button></kc-page-title>`,
})
class HostComponent {}

describe('KcPageTitleComponent', () => {
  const render = (): HTMLElement => {
    const fixture = TestBed.createComponent(HostComponent);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  };

  it('is the one level-1 heading with the text and id of the page', () => {
    const headings = render().querySelectorAll('h1');

    expect(headings).toHaveLength(1);
    expect(headings[0].textContent?.trim()).toBe('Settings');
    expect(headings[0].id).toBe('settings-title');
  });

  it('puts the commands of the page beside the heading, not inside it', () => {
    const host = render();

    expect(host.querySelector('.kc-page-title-commands button')).not.toBeNull();
    expect(host.querySelector('h1 button')).toBeNull();
  });
});
