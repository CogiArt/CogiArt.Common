// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { kcSwitchCommandTarget } from './kc-switch-command.helper';

const APPS = [
  { role: 'listen', name: 'Auditus' },
  { role: 'write', name: 'Dictor' },
  { role: 'conduct', name: 'Ratio' },
] as const;

describe('kcSwitchCommandTarget', () => {
  it.each([
    'Ich willl zu dictus',
    'Dictor',
    'dictor.',
    'diktor!',
    'zu Dictor',
    'Zum Dictor bitte',
    'Öffne Dictor',
    'oeffne mal Dictor',
    'Wechsle zu Dictor',
    'wechsel bitte zum Diktor',
    'Gehe zu Dictor',
    'geh zurück zu Dictor',
    'Ich will jetzt zu Dictor',
    'Ich möchte zu Dictor wechseln',
    'Kannst du Dictor öffnen?',
    'Bring mich zu Dictor',
    'open Dictor',
    'switch to Dictor',
    'Go to dictur please',
    'take me to Dictor',
    'I want to go to Dictor',
    'Could you open Dictor?',
    'ouvre Dictor',
    'va sur Dictor',
    'passe à Dictor',
    'Je veux aller dans Dictor',
    'apri Dictor',
    'vai a Dictor',
    'passa a Dictor per favore',
    'Voglio andare su Dictor',
    'portami a Dictor',
  ])('takes "%s" as a switch to Dictor', (text) => {
    expect(kcSwitchCommandTarget(text, APPS)).toBe('write');
  });

  it.each([
    ['Auditus', 'listen'],
    ['zu auditis', 'listen'],
    ['Ratio', 'conduct'],
    ['öffne ratjo', 'conduct'],
    ['go to ratio', 'conduct'],
  ])('takes "%s" as a switch to %s', (text, role) => {
    expect(kcSwitchCommandTarget(text, APPS)).toBe(role);
  });

  it.each([
    'Was macht Dictor?',
    'Was macht Dictor',
    'Wo ist Ratio?',
    'Gehe ich zu Dictor?',
    'Dictor?',
    'Ich will nicht zu Dictor',
    'Nicht zu Dictor wechseln',
    'Dictor zu',
    'Mach Dictor zu',
    'Diktor, schreibe einen Brief an Max',
    'Öffne Dictor und schreibe einen Brief',
    'Öffne die Notiz zu Dictor',
    'Schreib an Ratio',
    'Notizen zu Ratio',
    'die Ratio dahinter',
    'in ratio',
    'a ratio',
    'zum Doktor',
    'zu Doctor',
    'zu Victor',
    'open radio',
    'open patio',
    'öffne das Diktat',
    'Diktat',
    'open audit',
    'Auditor',
    'zu Dictor und Ratio',
    'zu',
    'öffne',
    '',
    'Ich will Dictor kündigen',
  ])('leaves "%s" to the app', (text) => {
    expect(kcSwitchCommandTarget(text, APPS)).toBeNull();
  });

  it('does not take a bare name while a question is open, but still a move to the app', () => {
    expect(kcSwitchCommandTarget('Dictor', APPS, true)).toBeNull();
    expect(kcSwitchCommandTarget('dictus.', APPS, true)).toBeNull();
    expect(kcSwitchCommandTarget('Dictor bitte', APPS, true)).toBeNull();
    expect(kcSwitchCommandTarget('zu Dictor', APPS, true)).toBe('write');
  });

  it('knows only the apps the shell lists, by the names it gives them', () => {
    expect(kcSwitchCommandTarget('zu Dictor', [APPS[0]])).toBeNull();
    expect(kcSwitchCommandTarget('zu Writer', [{ role: 'write', name: 'Writer' }])).toBe('write');
    expect(kcSwitchCommandTarget('zu dictus', [{ role: 'write', name: 'Writer' }])).toBeNull();
  });

  it.each(['zu Visus', 'open visus', 'va a wisus'])('knows the fourth app: %s', (text) => {
    expect(kcSwitchCommandTarget(text, [{ role: 'research', name: 'Visus' }])).toBe('research');
  });
});
