// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Two rules about what a page tells the client shell. Only the section jumps (main window), the hand-over receiver (bar window),
 * the shared appearance (chat panel, to which the shell posts nothing but that) and the shared sign-in (whose messages the shell
 * posts only to a listening window; its proof dialog asks the same way), the hidden page of the house and the frame of an app or house that takes part in the one
 * navigation and the frame around several apps may start the shell bridge, because a page that says it listens must handle what the shell then posts. Every address the library
 * loads goes through KcKeepPageService or leaves the page on purpose, so a shell signal never asks about unsaved input.
 */
import { readFileSync } from 'fs';
import { dirname, relative, resolve } from 'path';
import { fileURLToPath } from 'url';
import { collectFiles } from '../testing/source-files.testing';

const SRC_ROOT = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const isSource = (path: string): boolean => path.endsWith('.ts') && !path.endsWith('.spec.ts') && !path.endsWith('.testing.ts');
const FULL_LOAD_AFTER_UPDATE = 'reload/kc-page-loader.token.ts';
/** These two lines leave the page on purpose, so a window with unsaved input asks: the way to the house. */
const LEAVES_FOR_THE_HOUSE: readonly string[] = [
  'house-return/kc-house-sign-in.component.ts: location.assign(`${known}${location.pathname}${kcHouseReturnQuery(wanted)}`);',
  'house-return/kc-house-sign-in.component.ts: else location.assign(address);',
];
const filesMatching = (pattern: RegExp): string[] =>
  collectFiles(SRC_ROOT, isSource)
    .filter((file) => pattern.test(readFileSync(file, 'utf8')))
    .map((file) => relative(SRC_ROOT, file).replaceAll('\\', '/'))
    .sort();

describe('signals to the client shell (guard)', () => {
  it('starts the shell bridge only for the section jumps, the hand-over receiver, the panel that shows the appearance and the shared sign-in', () => {
    expect(filesMatching(/bridge\.start\(|inject\(KcShellBridgeService\)\.start\(/)).toEqual([
      'appearance/kc-shell-appearance.service.ts',
      'auth/linked-sign-in/kc-house-bar.component.ts',
      'auth/linked-sign-in/kc-linked-sign-in.service.ts',
      'auth/linked-sign-in/kc-shell-sign-out.service.ts',
      'auth/linked-sign-in/kc-sign-in-answer.service.ts',
      'bar/handover/kc-hand-over-target.service.ts',
      'frame/app-sections/kc-section-jump.service.ts',
      'frame/kc-app-frame.component.ts',
      'frame/outer/kc-frame-front.service.ts',
      'house-return/kc-house-proof.component.ts',
    ]);
  });

  it('loads an address only as a navigation that keeps the page', () => {
    const lines = collectFiles(SRC_ROOT, isSource).flatMap((file) => {
      const path = relative(SRC_ROOT, file).replaceAll('\\', '/');
      if (path === FULL_LOAD_AFTER_UPDATE) return [];
      return readFileSync(file, 'utf8')
        .split('\n')
        .filter((line) => line.includes('location.assign(') && !line.includes('keptPage.run('))
        .map((line) => `${path}: ${line.trim()}`);
    });

    expect(lines.filter((line) => !LEAVES_FOR_THE_HOUSE.includes(line))).toEqual([]);
  });
});
