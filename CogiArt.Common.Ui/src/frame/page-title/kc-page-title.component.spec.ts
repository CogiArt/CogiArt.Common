// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';
import { KC_FOLD_ALL_EVENT } from '../kc-fold-all.constants';
import { KcPageTitleComponent } from './kc-page-title.component';

@Component({
  imports: [KcPageTitleComponent],
  template: `<kc-page-title heading="Settings" headingId="settings-title"><button kcPageTitleCommands type="button">x</button></kc-page-title>`,
})
class HostComponent {}

describe('KcPageTitleComponent', () => {
  beforeEach(() => TestBed.configureTestingModule({ imports: [TranslateModule.forRoot()] }));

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

  it('has no commands for folding unless asked for', () => {
    expect(render().querySelector('.expand-all, .collapse-all')).toBeNull();
  });

  it('asks every section to open or close with one event each', () => {
    const fixture = TestBed.createComponent(KcPageTitleComponent);
    fixture.componentRef.setInput('heading', 'Settings');
    fixture.componentRef.setInput('foldAll', true);
    fixture.detectChanges();
    const asked: unknown[] = [];
    const listen = (event: Event): number => asked.push((event as CustomEvent).detail);
    document.addEventListener(KC_FOLD_ALL_EVENT, listen);
    const host = fixture.nativeElement as HTMLElement;

    host.querySelector<HTMLButtonElement>('button.collapse-all')?.click();
    host.querySelector<HTMLButtonElement>('button.expand-all')?.click();
    document.removeEventListener(KC_FOLD_ALL_EVENT, listen);

    expect(asked).toEqual([{ open: false }, { open: true }]);
  });

  it('puts the commands of the page beside the heading, not inside it', () => {
    const host = render();

    expect(host.querySelector('.kc-page-title-commands button')).not.toBeNull();
    expect(host.querySelector('h1 button')).toBeNull();
  });
});
