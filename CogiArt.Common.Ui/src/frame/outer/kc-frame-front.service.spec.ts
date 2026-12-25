// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { KcShellBridgeService } from '../../core/shell/kc-shell-bridge.service';
import { KcShellMessage } from '../../core/shell/kc-shell-message.type';
import { KcFrameFrontService } from './kc-frame-front.service';

describe('KcFrameFrontService', () => {
  let asked: string[];
  let hear: (message: KcShellMessage) => void;

  const create = (): KcFrameFrontService => {
    asked = [];
    TestBed.configureTestingModule({
      providers: [
        {
          provide: KcShellBridgeService,
          useValue: { start: () => undefined, signal: (path: string) => asked.push(path), onMessage: (listener: (message: KcShellMessage) => void) => ((hear = listener), () => undefined) },
        },
      ],
    });
    return TestBed.inject(KcFrameFrontService);
  };

  afterEach(() => Reflect.deleteProperty(window, '__KC_SHELL__'));

  it('takes the choice at once in a browser', () => {
    const front = create();
    front.start('listen');
    front.choose('write');
    expect(front.role()).toBe('write');
    expect(asked).toEqual([]);
  });

  it('only asks in a client with one frame and follows its front message', () => {
    Reflect.set(window, '__KC_SHELL__', { contract: 2, frame: true });
    const front = create();
    front.start('listen');
    front.choose('write');
    expect(front.role()).toBe('listen');
    expect(asked).toEqual(['/__shell/front?role=write']);
    hear({ type: 'front', role: 'write' });
    expect(front.role()).toBe('write');
  });
});
