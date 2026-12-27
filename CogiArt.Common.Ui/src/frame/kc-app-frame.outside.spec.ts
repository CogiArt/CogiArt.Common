// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { kcTestTranslation, useEnglish } from '../testing/kc-translation.testing';
import { settle } from '../testing/dom.testing';
import { KcAppFrameComponent } from './kc-app-frame.component';
import { KcIconTrayComponent } from './icons/kc-icon-tray.component';
import { KcFrameAction, KcFrameShell } from './outside/kc-frame-contract';
import { KC_FRAME_OUTSIDE } from './outside/kc-frame-outside.token';

@Component({
  selector: 'kc-outside-host-stub',
  imports: [KcAppFrameComponent],
  template: '<kc-app-frame role="write" logoLabel="Notes" [pages]="pages" profilePicture="/me.png" (signOutSelected)="signedOut = true"><p class="page-content">Body</p></kc-app-frame>',
})
class HostComponent {
  readonly pages = [{ id: 'drafts', path: '/drafts', label: 'Drafts', icon: KcIconTrayComponent }];
  signedOut = false;
}

describe('KcAppFrameComponent with the frame outside', () => {
  it('draws the content alone, reports what is to be drawn, takes actions and takes its report back', async () => {
    const reports: (KcFrameShell | null)[] = [];
    let act: (action: KcFrameAction) => void = () => undefined;
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        kcTestTranslation(),
        { provide: KC_FRAME_OUTSIDE, useValue: { report: (shell: KcFrameShell | null) => reports.push(shell), onAction: (handler: typeof act) => ((act = handler), () => undefined), othersUnsaved: () => false } },
      ],
    });
    useEnglish();
    const fixture = TestBed.createComponent(HostComponent);
    await settle(fixture);
    const host = fixture.nativeElement as HTMLElement;
    expect(host.querySelectorAll('header, .kc-frame-nav, footer').length).toBe(0);
    expect(host.querySelector('.page-content')?.textContent).toBe('Body');
    expect(reports.at(-1)).toMatchObject({ role: 'write', title: 'Notes', profilePicture: '/me.png', pages: [{ id: 'drafts', label: 'Drafts', path: '/drafts', symbol: 'notes' }] });
    // Actions meant for something else in the app never sign the person out.
    act({ type: 'bar', command: { type: 'draft' } });
    expect(fixture.componentInstance.signedOut).toBe(false);
    act({ type: 'signOut' });
    expect(fixture.componentInstance.signedOut).toBe(true);
    fixture.destroy();
    expect(reports.at(-1)).toBeNull();
  });
});
