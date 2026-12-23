// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { readFileSync } from 'fs';
import { dirname, join } from 'path';
import { fileURLToPath } from 'url';
import { Type } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { KC_ICON_EAR_SCALE, KC_ICON_VIEW_BOX } from './kc-icon.constants';
import { KcIconBrainComponent } from './kc-icon-brain.component';
import { KcIconEarComponent } from './kc-icon-ear.component';
import { KcIconEyeComponent } from './kc-icon-eye.component';
import { KcIconMouthComponent } from './kc-icon-mouth.component';

const PATH_DATA = /^(?:[MmLlHhVvCcSsQqTtAaZz]|-?\d*\.?\d+|[\s,-])+$/;

const EXPECTED_PATHS: readonly (readonly [string, Type<unknown>, readonly string[]])[] = [
  ['ear', KcIconEarComponent, [
    'M6.5 9.5a5.5 5.5 0 0 1 11 0c0 2.5-1.5 3.9-2.6 5.2-.9 1.1-1.3 2.1-1.5 3.2a2.1 2.1 0 0 1-4.1.1',
    'M10 9.5a2.3 2.3 0 0 1 4.4 1c0 1.3-.9 2.1-1.6 3-.5.7-.8 1.3-.8 2',
  ]],
  ['mouth', KcIconMouthComponent, [
    'M3.5 12.2c2.2-1.8 4.2-3.1 6.1-2.5.8.2 1.6.7 2.4.7s1.6-.5 2.4-.7c1.9-.6 3.9.7 6.1 2.5',
    'M3.5 12.2c2.6 3.3 5.4 5 8.5 5s5.9-1.7 8.5-5',
    'M5.5 12.3c2.2.8 4.3 1.1 6.5 1.1s4.3-.3 6.5-1.1',
  ]],
  ['brain', KcIconBrainComponent, [
    'M12 5.5a3.5 3.5 0 0 0-6.5 1.8A3.3 3.3 0 0 0 4 12.5a3.4 3.4 0 0 0 1.4 5.6A3.5 3.5 0 0 0 12 19.5',
    'M12 5.5a3.5 3.5 0 0 1 6.5 1.8 3.3 3.3 0 0 1 1.5 5.2 3.4 3.4 0 0 1-1.4 5.6A3.5 3.5 0 0 1 12 19.5',
    'M12 5.5v14',
    'M8.5 9.5c1 0 1.8.6 2.2 1.4',
    'M15.5 9.5c-1 0-1.8.6-2.2 1.4',
    'M7.5 14.5h2.7',
    'M13.8 14.5h2.7',
  ]],
  ['eye', KcIconEyeComponent, [
    'M3 12c2.3-4.1 5.3-6.2 9-6.2s6.7 2.1 9 6.2c-2.3 4.1-5.3 6.2-9 6.2S5.3 16.1 3 12z',
    'M8.8 12a3.2 3.2 0 1 0 6.4 0 3.2 3.2 0 1 0-6.4 0',
  ]],
];

const ROLE_COLOURS: readonly (readonly [string, Type<unknown>, string, string])[] = [
  ['ear', KcIconEarComponent, 'kc-icon-listen', '--kcRoleStripeListen'],
  ['mouth', KcIconMouthComponent, 'kc-icon-write', '--kcRoleStripeWrite'],
  ['brain', KcIconBrainComponent, 'kc-icon-conduct', '--kcRoleStripeConduct'],
  ['eye', KcIconEyeComponent, 'kc-icon-research', '--kcRoleStripeResearch'],
];

const ICON_STYLES = readFileSync(join(dirname(fileURLToPath(import.meta.url)), 'kc-icon.scss'), 'utf8');

const TOKENS = readFileSync(join(dirname(fileURLToPath(import.meta.url)), '..', '..', 'core', 'styles', 'standard-styles', 'standard-tokens.scss'), 'utf8');

const render = (type: Type<unknown>): HTMLElement => {
  const fixture = TestBed.createComponent(type);
  fixture.detectChanges();
  return fixture.nativeElement as HTMLElement;
};

describe('the role icons', () => {
  it.each(EXPECTED_PATHS)('%s: draws exactly the owner paths as strokes in a 24 box', (_name, type, paths) => {
    const svg = render(type).querySelector('svg')!;
    expect(svg.getAttribute('viewBox')).toBe('0 0 24 24');
    expect(svg.getAttribute('fill')).toBe('none');
    expect(svg.getAttribute('stroke')).toBe('currentColor');
    expect(svg.getAttribute('stroke-width')).toBe('1.75');
    expect(svg.getAttribute('stroke-linecap')).toBe('round');
    expect(svg.getAttribute('stroke-linejoin')).toBe('round');
    expect(svg.getAttribute('aria-hidden')).toBe('true');
    expect(svg.hasAttribute('style')).toBe(false);
    expect(Array.from(svg.querySelectorAll('path')).map((path) => path.getAttribute('d'))).toEqual([...paths]);
    for (const path of paths) expect(path).toMatch(PATH_DATA);
  });

  it('are distinct in their drawing', () => {
    const drawings = EXPECTED_PATHS.map(([, , paths]) => paths.join('|'));
    expect(new Set(drawings).size).toBe(EXPECTED_PATHS.length);
  });

  it.each(ROLE_COLOURS)('%s: carries the class of its role and the stylesheet colours that class from the role token', (_name, type, roleClass, token) => {
    expect(render(type).classList).toContain(roleClass);
    const rule = new RegExp(`:host\\(\\.${roleClass}\\)\\s*\\{[^}]*color:\\s*var\\(${token}\\)`);
    expect(ICON_STYLES).toMatch(rule);
  });

  it('have no selected input and no headline or focus colour', () => {
    for (const [, type] of ROLE_COLOURS) {
      const host = render(type);
      expect(host.classList).not.toContain('kc-icon-selected');
      expect((TestBed.createComponent(type).componentInstance as Record<string, unknown>)['selected']).toBeUndefined();
    }
    expect(ICON_STYLES).not.toMatch(/colorHeadline|colorFocus|kc-icon-selected/);
  });
});
describe('the role icon size and stroke', () => {
  it('are tokens in the standard tokens, the icon at least 24px and the stroke at least 2', () => {
    const size = TOKENS.match(/--kcRoleIconSize:\s*(\d+)px;/);
    const stroke = TOKENS.match(/--kcRoleIconStroke:\s*(\d+(?:\.\d+)?);/);
    expect(size).not.toBeNull();
    expect(stroke).not.toBeNull();
    expect(Number(size![1])).toBeGreaterThanOrEqual(24);
    expect(Number(stroke![1])).toBeGreaterThanOrEqual(2);
  });

  it('are taken from the tokens by the shared icon stylesheet, with no fixed size left', () => {
    expect(ICON_STYLES).toMatch(/svg\s*\{[^}]*width:\s*var\(--kcRoleIconSize\)/);
    expect(ICON_STYLES).toMatch(/svg\s*\{[^}]*height:\s*var\(--kcRoleIconSize\)/);
    expect(ICON_STYLES).toMatch(/path\s*\{[^}]*stroke-width:\s*var\(--kcRoleIconStroke\)/);
    expect(ICON_STYLES).not.toMatch(/\d+(?:\.\d+)?em/);
  });

  it('are shared: no icon component brings its own size or stroke override', () => {
    for (const [, type] of ROLE_COLOURS) {
      const host = render(type);
      expect(host.querySelector('svg')!.hasAttribute('style')).toBe(false);
    }
  });
});

const BOX_CENTRE = 12;
const OWNER_BOXES = { ear: { width: 11, height: 16.05 }, mouth: { width: 17 }, brain: { width: 16 } };
const MIN_WIDTH_RATIO = 0.85;
const STROKE_UNITS = 2;
const BOX_EDGE = 24;

describe('the ear icon fills its box like mouth and brain', () => {
  it('wraps the two owner paths in one group scaled about the centre by the named constant', () => {
    const svg = render(KcIconEarComponent).querySelector('svg')!;
    const group = svg.querySelector(':scope > g')!;
    expect(group.getAttribute('transform')).toBe(`translate(${BOX_CENTRE} ${BOX_CENTRE}) scale(${KC_ICON_EAR_SCALE}) translate(-${BOX_CENTRE} -${BOX_CENTRE})`);
    expect(group.querySelectorAll(':scope > path')).toHaveLength(2);
    expect(svg.querySelectorAll(':scope > path')).toHaveLength(0);
    expect(KC_ICON_VIEW_BOX).toBe('0 0 24 24');
  });

  it('keeps the visual stroke equal to the siblings: the ear stroke is the stroke token divided by the scale token, which equals the constant', () => {
    const token = TOKENS.match(/--kcRoleIconEarScale:\s*(\d+(?:\.\d+)?);/);
    expect(token).not.toBeNull();
    expect(Number(token![1])).toBe(KC_ICON_EAR_SCALE);
    expect(ICON_STYLES).toMatch(/:host\(\.kc-icon-listen\)\s+path\s*\{[^}]*stroke-width:\s*calc\(var\(--kcRoleIconStroke\)\s*\/\s*var\(--kcRoleIconEarScale\)\)/);
    expect(render(KcIconEarComponent).hasAttribute('style')).toBe(false);
  });

  it('has a drawn width of at least 0.85 of mouth and brain, and stays inside the 24 box with its stroke', () => {
    const earWidth = OWNER_BOXES.ear.width * KC_ICON_EAR_SCALE + STROKE_UNITS;
    expect(earWidth / (OWNER_BOXES.mouth.width + STROKE_UNITS)).toBeGreaterThanOrEqual(MIN_WIDTH_RATIO);
    expect(earWidth / (OWNER_BOXES.brain.width + STROKE_UNITS)).toBeGreaterThanOrEqual(MIN_WIDTH_RATIO);
    expect(OWNER_BOXES.ear.height * KC_ICON_EAR_SCALE + STROKE_UNITS).toBeLessThanOrEqual(BOX_EDGE);
  });
});
