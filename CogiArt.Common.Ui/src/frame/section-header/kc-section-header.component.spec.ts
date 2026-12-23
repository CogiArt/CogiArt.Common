// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ComponentFixture, TestBed } from '@angular/core/testing';
import { KcIconNotesComponent } from '../icons/kc-icon-notes.component';
import { KcSectionHeaderComponent } from './kc-section-header.component';

describe('KcSectionHeaderComponent', () => {
  let fixture: ComponentFixture<KcSectionHeaderComponent>;

  const host = (): HTMLElement => fixture.nativeElement as HTMLElement;
  const button = (): HTMLButtonElement | null => host().querySelector('h2 > button');

  const render = (inputs: Record<string, unknown>): void => {
    fixture = TestBed.createComponent(KcSectionHeaderComponent);
    for (const [name, value] of Object.entries({ heading: 'For all apps', ...inputs })) {
      fixture.componentRef.setInput(name, value);
    }
    fixture.detectChanges();
  };

  it('is a plain level-2 heading while no expanded state is given', () => {
    render({});

    expect(host().querySelector('h2')?.textContent?.trim()).toBe('For all apps');
    expect(button()).toBeNull();
  });

  it('is one real button that names its section and points at the body it controls', () => {
    render({ expanded: true, controls: 'section-ai' });

    expect(button()?.textContent?.trim()).toBe('For all apps');
    expect(button()?.getAttribute('type')).toBe('button');
    expect(button()?.getAttribute('aria-controls')).toBe('section-ai');
  });

  it('says in aria-expanded whether the section is open and turns the arrow', () => {
    render({ expanded: true, controls: 'section-ai' });
    const open = button()?.querySelector('svg')?.getAttribute('data-icon');

    fixture.componentRef.setInput('expanded', false);
    fixture.detectChanges();

    expect(button()?.getAttribute('aria-expanded')).toBe('false');
    expect(button()?.querySelector('svg')?.getAttribute('data-icon')).not.toBe(open);
  });

  it('emits toggled once per click', () => {
    render({ expanded: false, controls: 'section-ai' });
    const toggled = vi.fn();
    fixture.componentInstance.toggled.subscribe(toggled);

    button()?.click();
    button()?.click();

    expect(toggled).toHaveBeenCalledTimes(2);
  });

  it('wears the icon and the colour of the role it belongs to', () => {
    render({ role: 'write' });

    expect(host().querySelector('h2 .section-header')?.classList).toContain('section-role-write');
    expect(host().querySelector('h2 .section-icon svg')).not.toBeNull();
  });

  it('has no role colour without a role', () => {
    render({});

    expect(host().querySelector('h2 .section-header')?.className).not.toContain('section-role-');
  });

  it('shows the icon the app passes in, and none without it', () => {
    render({});
    expect(host().querySelector('kc-icon-notes')).toBeNull();

    fixture.componentRef.setInput('icon', KcIconNotesComponent);
    fixture.detectChanges();

    expect(host().querySelector('h2 kc-icon-notes')).not.toBeNull();
  });
});
