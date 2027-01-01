// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { textOf } from '../../testing/dom.testing';
import { SessionStateService } from '../shared/session-state.service';
import { KC_SIGN_IN_SILENT_WAIT_MS } from './kc-linked-sign-in.constants';
import { KcLinkedSignInComponent } from './kc-linked-sign-in.component';
import { KcLinkedSignInService } from './kc-linked-sign-in.service';
import { KcShellSignOutService } from './kc-shell-sign-out.service';
import { KcSignedOutNoticeComponent } from './kc-signed-out-notice.component';
import {
  answerStart,
  configureLinkedSignIn,
  FINISH_URL,
  LinkedSignInContext,
  LinkedSignInShell,
  post,
  RELEASE,
  SILENT_ADDRESS,
  signInAddresses,
  SOURCE_URL,
  START_URL,
  tickShell,
  VISIBLE_ADDRESS,
} from './linked-sign-in.testing';

@Component({
  imports: [KcLinkedSignInComponent],
  template: `<kc-linked-sign-in retryOnFocus (signedIn)="count = count + 1">
    <ng-template><input type="password" id="own-password" /></ng-template>
  </kc-linked-sign-in>`,
})
class HostComponent {
  count = 0;
}

describe('KcLinkedSignInComponent', () => {
  let context: LinkedSignInContext;
  let fixture: ComponentFixture<HostComponent>;
  let host: HTMLElement;

  const render = async (): Promise<void> => {
    await tickShell();
    fixture.detectChanges();
  };
  const create = async (shell?: LinkedSignInShell, source: string | null = '', atHouse = false): Promise<void> => {
    context = configureLinkedSignIn(
      shell,
      atHouse ? [{ provide: SessionStateService, useValue: { state: signal({ signInAtHouse: true }) } }] : [],
    );
    fixture = TestBed.createComponent(HostComponent);
    host = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    context.http.match(SOURCE_URL).forEach((request) => request.flush({ name: source }));
    await render();
  };
  const password = (): Element | null => host.querySelector('#own-password');
  const button = (): HTMLButtonElement | null => host.querySelector('#kc-linked-sign-in');

  beforeEach(() => vi.useFakeTimers());
  afterEach(() => {
    context.http.verify();
    vi.useRealTimers();
    TestBed.resetTestingModule();
  });

  it('shows the waiting text and never the password form while it asks, then tells the app', async () => {
    await create();
    expect(textOf(host)).toBe('Opening with your sign-in …');
    expect(password()).toBeNull();

    await answerStart(context.http);
    await post(context.shell, { type: 'roles', self: 'write', roles: [{ role: 'listen', name: 'Alpha', state: 'answers', handover: true }] });
    fixture.detectChanges();
    expect(textOf(host)).toBe('Opening with your Alpha sign-in …');
    await post(context.shell, { type: 'sign-in-result', status: 'done', release: RELEASE });
    context.http.expectOne(FINISH_URL).flush(null, { status: 204, statusText: 'x' });
    await render();

    expect(fixture.componentInstance.count).toBe(1);
    expect(password()).toBeNull();
  });

  it('at the house shows why the silent try ended and a button instead of the card', async () => {
    await create(undefined, 'Alpha', true);
    await answerStart(context.http);
    await vi.advanceTimersByTimeAsync(KC_SIGN_IN_SILENT_WAIT_MS);
    fixture.detectChanges();

    expect(password()).toBeNull();
    expect(host.querySelector('#kc-linked-own-password')).toBeNull();
    expect(textOf(host)).toContain('Sign in');
    button()?.click();
    await answerStart(context.http);
  });

  it('at the house says that the sign-in cannot be reached without naming a password', async () => {
    await create(undefined, 'Alpha', true);
    context.http.expectOne(START_URL).flush({ reason: 'unreachable' }, { status: 409, statusText: 'x' });
    await render();

    expect(textOf(host)).toContain('Alpha cannot be reached right now. Try again in a moment.');
    expect(textOf(host)).not.toContain('password');
  });

  describe('a click while the sign-in cannot be reached', () => {
    const UNREACHED = 'Alpha cannot be reached right now.';
    const neededAtHouse = async (): Promise<void> => {
      await create(undefined, 'Alpha', true);
      await answerStart(context.http);
      await post(context.shell, { type: 'sign-in-result', status: 'signed-out' });
      fixture.detectChanges();
      expect(textOf(host)).not.toContain('cannot be reached');
    };

    it('says so when the client finds it unavailable, and the button asks again', async () => {
      await neededAtHouse();

      button()?.click();
      await answerStart(context.http);
      await post(context.shell, { type: 'sign-in-result', status: 'failed', reason: 'unavailable' });
      fixture.detectChanges();

      expect(textOf(host)).toContain(UNREACHED);
      expect(button()?.disabled).toBe(false);
      button()?.click();
      await answerStart(context.http);
      await post(context.shell, { type: 'sign-in-result', status: 'signed-out' });
    });

    it('stays as it was for a silent try the client finds unavailable', async () => {
      await create(undefined, 'Alpha', true);
      await answerStart(context.http);
      await post(context.shell, { type: 'sign-in-result', status: 'failed', reason: 'unavailable' });
      fixture.detectChanges();

      expect(textOf(host)).not.toContain('cannot be reached');
      expect(button()).not.toBeNull();
    });
  });

  it('outside the house offers the own password with the reason after a click that finds the sign-in unavailable', async () => {
    await create(undefined, 'Alpha');
    await answerStart(context.http);
    await post(context.shell, { type: 'sign-in-result', status: 'signed-out' });
    fixture.detectChanges();

    button()?.click();
    await answerStart(context.http);
    await post(context.shell, { type: 'sign-in-result', status: 'failed', reason: 'unavailable' });
    fixture.detectChanges();

    expect(textOf(host)).toContain('Alpha cannot be reached right now.');
    expect(textOf(host)).toContain('Emergency password');
    expect(password()).not.toBeNull();
  });

  it('offers the button when the person is needed, and asks visibly on it', async () => {
    await create();
    await answerStart(context.http);
    await post(context.shell, { type: 'sign-in-result', status: 'signed-out' });
    fixture.detectChanges();
    expect(password()).toBeNull();

    button()?.click();
    await answerStart(context.http);
    fixture.detectChanges();

    expect(signInAddresses(context.shell)).toEqual([SILENT_ADDRESS, VISIBLE_ADDRESS]);
    expect(button()).not.toBeNull();
    await post(context.shell, { type: 'sign-in-result', status: 'refused' });
    fixture.detectChanges();
    expect(password()).not.toBeNull();
  });

  it('shows the own sign-in as emergency password when the app is not linked', async () => {
    await create();
    context.http.expectOne(START_URL).flush({ reason: 'not-linked' }, { status: 409, statusText: 'Conflict' });
    await render();

    expect(textOf(host)).toContain('Emergency password');
    expect(password()).not.toBeNull();
  });

  const refuse = async (reason: string): Promise<void> => {
    context.http.expectOne(START_URL).flush({ reason }, { status: 409, statusText: 'Conflict' });
    await render();
  };
  const roles = async (): Promise<void> => {
    await post(context.shell, { type: 'roles', self: 'write', roles: [{ role: 'listen', name: 'Alpha', state: 'silent', handover: true }] });
    fixture.detectChanges();
  };

  it('shows the button for a pending sign-out, and after the click the form with the source named as unreachable', async () => {
    await create();
    await refuse('sign-out-pending');
    expect(password()).toBeNull();

    button()?.click();
    await refuse('sign-out-pending');
    await roles();

    expect(textOf(host)).toContain('Alpha cannot be reached right now.');
    expect(textOf(host)).toContain('Emergency password');
    expect(password()).not.toBeNull();
    expect(button()).toBeNull();
  });

  it('says it without a name when the shell has named none', async () => {
    await create();
    await refuse('unreachable');

    expect(textOf(host)).toContain('The sign-in cannot be reached right now.');
    expect(password()).not.toBeNull();
  });

  it.each(['not-linked', 'no-right'])('says nothing about reaching anything for %s', async (reason) => {
    await create();
    await refuse(reason);

    expect(textOf(host)).not.toContain('cannot be reached');
    expect(password()).not.toBeNull();
  });

  it('labels it too inside an older shell, without any sign-in address', async () => {
    await create({ signIn: false });

    expect(textOf(host)).toContain('Emergency password');
    expect(password()).not.toBeNull();
    expect(context.shell.navigations).toEqual([]);
  });

  it('shows the own sign-in unchanged in a plain browser', async () => {
    await create({ contract: null });

    expect(textOf(host)).toBe('');
    expect(password()).not.toBeNull();
  });

  it('asks again quietly when the window gets the focus', async () => {
    await create();
    await answerStart(context.http);
    await post(context.shell, { type: 'sign-in-result', status: 'signed-out' });

    window.dispatchEvent(new Event('focus'));
    fixture.detectChanges();

    expect(button()).not.toBeNull();
    await answerStart(context.http);
    await post(context.shell, { type: 'sign-in-result', status: 'signed-out' });
  });

  it('offers the own password while it waits for the person', async () => {
    await create();
    await answerStart(context.http);
    await post(context.shell, { type: 'sign-in-result', status: 'signed-out' });
    fixture.detectChanges();
    expect(password()).toBeNull();

    host.querySelector<HTMLAnchorElement>('#kc-linked-own-password')?.click();
    await render();

    expect(password()).not.toBeNull();
    expect(button()).toBeNull();
    expect(textOf(host)).toContain('Emergency password');
  });

  it('shows the password at once and calls it no emergency one when nothing is linked', async () => {
    await create(undefined, null);
    await answerStart(context.http);
    await post(context.shell, { type: 'sign-in-result', status: 'signed-out' });
    fixture.detectChanges();

    expect(password()).not.toBeNull();
    expect(button()).toBeNull();
    expect(textOf(host)).not.toContain('Emergency password');
  });

  it('names the source before anyone is signed in', async () => {
    await create(undefined, 'Beta');

    expect(textOf(host)).toBe('Opening with your Beta sign-in …');
    await answerStart(context.http);
    await post(context.shell, { type: 'sign-in-result', status: 'refused' });
  });

  it('leads back to the shared sign-in after the person chose the own password', async () => {
    await create();
    await answerStart(context.http);
    await post(context.shell, { type: 'sign-in-result', status: 'signed-out' });
    fixture.detectChanges();
    host.querySelector<HTMLAnchorElement>('#kc-linked-own-password')?.click();
    await render();
    expect(TestBed.inject(KcLinkedSignInService).phase()).toBe('own-chosen');

    host.querySelector<HTMLAnchorElement>('#kc-linked-back')?.click();
    await answerStart(context.http);
    fixture.detectChanges();

    expect(signInAddresses(context.shell).at(-1)).toBe(VISIBLE_ADDRESS);
    expect(password()).toBeNull();
    await post(context.shell, { type: 'sign-in-result', status: 'refused' });
  });
});

describe('KcSignedOutNoticeComponent', () => {
  afterEach(() => TestBed.resetTestingModule());

  it('shows nothing until the session has ended and the page is held, then the notice with its button', async () => {
    configureLinkedSignIn();
    const signOut = TestBed.inject(KcShellSignOutService);
    const release = vi.spyOn(signOut, 'release');
    vi.spyOn(signOut, 'holding').mockReturnValue(true);
    const kept = vi.spyOn(signOut, 'keptSignedOut').mockReturnValue(false);
    const empty = TestBed.createComponent(KcSignedOutNoticeComponent);
    empty.detectChanges();
    expect(textOf(empty.nativeElement as HTMLElement)).toBe('');

    kept.mockReturnValue(true);
    const fixture = TestBed.createComponent(KcSignedOutNoticeComponent);
    fixture.detectChanges();
    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('#kc-signed-out-continue')?.click();

    expect(textOf(fixture.nativeElement as HTMLElement)).toContain('You are signed out.');
    expect(release).toHaveBeenCalledTimes(1);
  });


});
