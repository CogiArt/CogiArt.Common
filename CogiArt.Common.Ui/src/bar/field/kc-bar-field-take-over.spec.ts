// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component, signal, viewChild } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { KcBarOrigin } from '../provenance/kc-bar-origin.constants';
import { KcBarRun } from '../provenance/kc-bar-run.interface';
import { KcBarFieldDirective } from './kc-bar-field.directive';

@Component({
  selector: 'kc-take-over-host',
  imports: [KcBarFieldDirective],
  template: `<textarea [kcBarField]="text()" [value]="text()" (textChange)="text.set($event.text)"></textarea>`,
})
class HostComponent {
  readonly text = signal('');
  readonly field = viewChild.required(KcBarFieldDirective);
}

const run = (origin: KcBarRun['origin'], text: string): KcBarRun => ({ origin, text });

describe('KcBarFieldDirective take over and release', () => {
  let host: HostComponent;
  let element: HTMLTextAreaElement;

  beforeEach(() => {
    const fixture = TestBed.createComponent(HostComponent);
    fixture.autoDetectChanges();
    host = fixture.componentInstance;
    element = fixture.nativeElement.querySelector('textarea');
  });

  it('appends runs with their origins and overwrites nothing', () => {
    host.text.set('old ');
    TestBed.tick();

    host.field().takeOver([run(KcBarOrigin.TYPED, 'typed '), run(KcBarOrigin.DICTATED, 'spoken')]);

    expect(element.value).toBe('old typed spoken');
    expect(host.field().takeSubmission()).toEqual([
      run(KcBarOrigin.FOREIGN, 'old '),
      run(KcBarOrigin.TYPED, 'typed '),
      run(KcBarOrigin.DICTATED, 'spoken'),
    ]);
    TestBed.tick();
    expect(host.text()).toBe('old typed spoken');
    expect(host.field().runs()).toHaveLength(3);
  });

  it('keeps the origins when the app learns the text only afterwards', () => {
    host.field().takeOver([run(KcBarOrigin.TYPED, 'mine')]);
    TestBed.tick();

    expect(host.field().takeSubmission()).toEqual([run(KcBarOrigin.TYPED, 'mine')]);
  });

  it('releases the sent start and keeps what came after with its origins', () => {
    host.field().takeOver([run(KcBarOrigin.TYPED, 'sent'), run(KcBarOrigin.DICTATED, ' more')]);

    host.field().release([run(KcBarOrigin.TYPED, 'sent')]);

    expect(element.value).toBe(' more');
    expect(host.field().runs()).toEqual([run(KcBarOrigin.DICTATED, ' more')]);
    expect(host.text()).toBe(' more');
  });

  it('leaves a field alone that no longer starts with the sent text', () => {
    host.field().takeOver([run(KcBarOrigin.TYPED, 'other')]);

    host.field().release([run(KcBarOrigin.TYPED, 'sent')]);

    expect(element.value).toBe('other');
  });
});
