// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Two rules about what a page tells the client shell. Only the section jumps (main window), the hand-over receiver (bar window),
 * the shared appearance (chat panel, to which the shell posts nothing but that) and the shared sign-in (whose messages the shell
 * posts only to a listening window), the hidden page of the house and the frame of an app or house that takes part in the one
 * navigation may start the shell bridge, because a page that says it listens must handle what the shell then posts. Every address the library
 * loads goes through KcKeepPageService or leaves the page on purpose, so a shell signal never asks about unsaved input.
 */
import { readFileSync } from 'fs';
import { dirname, relative, resolve } from 'path';
import { fileURLToPath } from 'url';
import { collectFiles } from '../testing/source-files.testing';

const SRC_ROOT = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const isSource = (path: string): boolean => path.endsWith('.ts') && !path.endsWith('.spec.ts') && !path.endsWith('.testing.ts');
/** These leave the page on purpose, so a window with unsaved input asks: the full load after an update, and the way to the house. */
const LEAVES_THE_PAGE = ['reload/kc-page-loader.token.ts', 'house-return/kc-house-sign-in.component.ts'];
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
    ]);
  });

  it('loads an address only as a navigation that keeps the page', () => {
    const lines = collectFiles(SRC_ROOT, isSource)
      .filter((file) => !LEAVES_THE_PAGE.includes(relative(SRC_ROOT, file).replaceAll('\\', '/')))
      .flatMap((file) => readFileSync(file, 'utf8').split('\n'));

    expect(lines.filter((line) => line.includes('location.assign(') && !line.includes('keptPage.run('))).toEqual([]);
  });
});
