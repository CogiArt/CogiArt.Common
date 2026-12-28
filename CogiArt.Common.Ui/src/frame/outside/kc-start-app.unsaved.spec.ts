// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ApplicationRef, Component, inject, signal, WritableSignal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { KcHandOverService } from '../../bar/handover/kc-hand-over.service';
import { KcBarComponent } from '../../bar/kc-bar.component';
import { kcPageShowsWork } from '../../core/page-update/kc-page-shows-work.helper';
import { kcReportUnsavedInput } from '../../core/unsaved-input/kc-report-unsaved-input.helper';
import { AudioCaptureService } from '../../speech/media/audio-capture.service';
import { fakeStream, installAudio, removeAudio } from '../../testing/fake-audio.testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation } from '../../testing/kc-translation.testing';
import { KcFrameHandle, KcFrameMount } from './kc-frame-contract';
import { kcStartApp } from './kc-start-app';

let awaiting: WritableSignal<boolean>;
let text: WritableSignal<string>;
let capture: AudioCaptureService;
let handOver: KcHandOverService;
let application: ApplicationRef;

@Component({
  selector: 'kc-unsaved-stub',
  imports: [KcBarComponent],
  template: `<kc-bar role="write" roleName="Dictor" [awaitingAnswer]="awaiting()" />`,
})
class StubComponent {
  readonly awaiting = signal(false);

  constructor() {
    const typed = signal('');
    awaiting = this.awaiting;
    text = typed;
    capture = inject(AudioCaptureService);
    handOver = inject(KcHandOverService);
    application = inject(ApplicationRef);
    kcReportUnsavedInput({ input: () => typed().trim() !== '' });
  }
}

const openQuestion = (): void => {
  awaiting.set(true);
  application.tick();
};

describe('kcStartApp: what keeps the frame from leaving an app', () => {
  let handle: KcFrameHandle;

  beforeEach(async () => {
    let mount: KcFrameMount | undefined;
    vi.stubGlobal('kcFrameHost', { register: (found: KcFrameMount) => (mount = found) });
    await kcStartApp(StubComponent, { providers: [provideRouter([]), kcTestConfig(), kcTestTranslation()] });
    const element = document.createElement('div');
    document.body.append(element);
    handle = await mount!(element, { version: 1, name: 'notes', base: '/notes', apiBase: '/notes/api', assetBase: '/notes/', nonce: '', quiet: true, report: () => undefined, othersUnsaved: () => false });
  });

  afterEach(() => {
    handle.destroy();
    vi.unstubAllGlobals();
    TestBed.resetTestingModule();
  });

  it('lets an open question without typed text be left', () => {
    openQuestion();

    expect(handle.unsaved()).toBe(false);
  });

  it('counts an open question as work for every update check of the document', () => {
    expect(kcPageShowsWork(document)).toBe(false);

    openQuestion();

    expect(kcPageShowsWork(document)).toBe(true);
  });

  it('keeps an open question with typed text the app reports', () => {
    openQuestion();
    text.set('a note about apples');

    expect(handle.unsaved()).toBe(true);
  });

  it('keeps a running recording', async () => {
    const devices = installAudio();
    devices.getUserMedia.mockResolvedValue(fakeStream().stream);
    await capture.start(null, () => undefined, () => undefined);

    expect(handle.unsaved()).toBe(true);
    capture.release();
    removeAudio();
  });

  it('keeps a hand-over in progress', () => {
    vi.spyOn(handOver, 'pending').mockReturnValue(true);

    expect(handle.unsaved()).toBe(true);
  });
});
