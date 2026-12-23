// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DOCUMENT } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { documentWithShell, fakeShell } from '../../testing/fake-shell.testing';
import { KcAppSectionsComponent } from './kc-app-sections.component';

describe('KcAppSectionsComponent with the shell bridge', () => {
  it('gives the fourth app a row and the house none', () => {
    const shell = fakeShell();
    TestBed.configureTestingModule({
      imports: [KcAppSectionsComponent, TranslateModule.forRoot()],
      providers: [provideRouter([]), { provide: DOCUMENT, useValue: documentWithShell(shell) }],
    });
    const fixture = TestBed.createComponent(KcAppSectionsComponent);
    fixture.componentRef.setInput('page', 'settings');
    fixture.componentRef.setInput('role', 'write');
    fixture.detectChanges();
    const host = fixture.nativeElement as HTMLElement;

    shell.post({
      kc: 2,
      type: 'roles',
      self: 'write',
      roles: [
        { role: 'research', name: 'Delta', state: 'answers', handover: true },
        { role: 'home', name: 'House', state: 'answers', handover: false },
        { role: 'dance', name: 'Beta', state: 'answers', handover: true },
      ],
    });
    fixture.detectChanges();

    expect(host.querySelectorAll('.kc-sections-row')).toHaveLength(1);
    expect(host.querySelector('.kc-sections-open')!.textContent).toContain('Delta');
    expect(host.textContent).not.toContain('House');
  });

  it('shows the listed app, asks for its section and keeps the failure after the roles that follow', () => {
    const shell = fakeShell();
    const view = Object.assign(shell.view, { innerHeight: 800, getComputedStyle: window.getComputedStyle.bind(window) });
    const documentWithShell = new Proxy(document, {
      get: (target, property) => {
        if (property === 'defaultView') return view;
        const value = Reflect.get(target, property) as unknown;
        return typeof value === 'function' ? value.bind(target) : value;
      },
    });
    TestBed.configureTestingModule({
      imports: [KcAppSectionsComponent, TranslateModule.forRoot()],
      providers: [provideRouter([]), { provide: DOCUMENT, useValue: documentWithShell }],
    });
    const fixture = TestBed.createComponent(KcAppSectionsComponent);
    fixture.componentRef.setInput('page', 'settings');
    fixture.componentRef.setInput('role', 'write');
    fixture.detectChanges();
    const host = fixture.nativeElement as HTMLElement;
    const roles = {
      kc: 2,
      type: 'roles',
      self: 'write',
      roles: [{ role: 'listen', name: 'Alpha', state: 'answers', handover: true }],
    };

    shell.post(roles);
    fixture.detectChanges();
    host.querySelector<HTMLButtonElement>('button.kc-sections-open')!.click();

    expect(shell.navigations).toContain('/__shell/open?role=listen&page=settings&top=0');
    shell.post({ kc: 2, type: 'open-result', role: 'listen', status: 'failed', reason: 'unavailable' });
    shell.post(roles);
    fixture.detectChanges();
    expect(host.querySelector('[role="alert"]')).not.toBeNull();
  });
});
