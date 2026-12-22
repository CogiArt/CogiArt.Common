// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { readFileSync } from 'fs';
import { dirname, join, resolve } from 'path';
import { fileURLToPath } from 'url';
import { Type } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import {
  KcIconBookOpenComponent,
  KcIconChatComponent,
  KcIconFilterComponent,
  KcIconNotesComponent,
  KcIconNotificationComponent,
  KcIconRefreshComponent,
  KcIconSettingComponent,
  KcIconSignOutComponent,
  KcIconTrayComponent,
  KcIconUserComponent,
} from '../index';

const ICON_FOLDER = dirname(fileURLToPath(import.meta.url));
const ICONS: readonly (readonly [string, Type<unknown>])[] = [
  ['notes', KcIconNotesComponent],
  ['tray', KcIconTrayComponent],
  ['refresh', KcIconRefreshComponent],
  ['user', KcIconUserComponent],
  ['setting', KcIconSettingComponent],
  ['chat', KcIconChatComponent],
  ['book-open', KcIconBookOpenComponent],
  ['notification', KcIconNotificationComponent],
  ['sign-out', KcIconSignOutComponent],
  ['filter', KcIconFilterComponent],
];

describe('frame icons', () => {
  afterEach(() => TestBed.resetTestingModule());

  it.each(ICONS)('%s is one decorative svg without ids', (_name, icon) => {
    const fixture = TestBed.createComponent(icon);
    fixture.detectChanges();
    const host = fixture.nativeElement as HTMLElement;

    expect(host.querySelectorAll('svg')).toHaveLength(1);
    expect(host.querySelector('svg')?.getAttribute('aria-hidden')).toBe('true');
    expect(host.querySelector('svg')?.getAttribute('focusable')).toBe('false');
    expect(host.querySelector('[id]')).toBeNull();
  });

  it.each(ICONS)('%s paints only in the colour around it', (name) => {
    const source = readFileSync(resolve(join(ICON_FOLDER, 'kc-icon-' + name + '.component.ts')), 'utf8');
    const paints = [...source.matchAll(/(?:fill|stroke)="([^"]+)"/g)].map((match) => match[1]);

    expect(paints.filter((paint) => paint !== 'currentColor' && paint !== 'none')).toEqual([]);
    expect(source).toContain('currentColor');
  });
});
