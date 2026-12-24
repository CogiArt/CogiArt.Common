// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { appLinkName } from './app-link-name.helper';
import { normalizeAppLinkClients, normalizeAppLinkPreview, normalizeAppLinkStatus } from './app-link-normalize.helper';

describe('appLinkName', () => {
  const names = ['None', 'Preview', 'Active'] as const;

  it('reads the number the API sends by default and the string an app with the enum converter sends', () => {
    expect(appLinkName(2, names, 'None')).toBe('Active');
    expect(appLinkName('Active', names, 'None')).toBe('Active');
    expect(appLinkName('active', names, 'None')).toBe('Active');
  });

  it('gives the fallback for an unknown number, text or type', () => {
    expect(appLinkName(9, names, 'None')).toBe('None');
    expect(appLinkName('nope', names, 'None')).toBe('None');
    expect(appLinkName(null, names, 'None')).toBe('None');
  });
});

describe('app link normalizers', () => {
  it('keeps the C# declaration order of every enum', () => {
    const states = [0, 1, 2, 3].map((state) => normalizeAppLinkStatus({ state }).state);
    const problems = [0, 1, 2, 3, 4, 5].map((problem) => normalizeAppLinkStatus({ problem }).problem);
    const kinds = normalizeAppLinkPreview({ notes: { providers: [0, 1, 2, 3, 4, 5].map((kind) => ({ kind })) } }).notes.providers.map((entry) => entry.kind);
    const clients = normalizeAppLinkClients({ clients: [0, 1, 2].map((state) => ({ state })) }).clients.map((client) => client.state);

    expect(states).toEqual(['None', 'Preview', 'Active', 'Revoked']);
    expect(problems).toEqual(['None', 'Unreachable', 'Refused', 'Unreadable', 'ReconnectNeeded', 'ApplyFailed']);
    expect(kinds).toEqual(['Shared', 'Replaces', 'OnlyHere', 'AddressRefused', 'Removed', 'NotAccepted']);
    expect(clients).toEqual(['Waiting', 'Active', 'Revoked']);
  });

  it('reads the shared profile and the sections the link may not have', () => {
    const read = normalizeAppLinkStatus({ missingSections: ['profile'], profileName: 'Alex Example', pictureVersion: 'v1' });

    expect(read.missingSections).toEqual(['profile']);
    expect([read.profileName, read.pictureVersion]).toEqual(['Alex Example', 'v1']);
    expect(normalizeAppLinkStatus({}).missingSections).toEqual([]);
    expect(normalizeAppLinkStatus({}).pictureVersion).toBeNull();
  });

  it('reads the announced fields and does without them', () => {
    const kinds = normalizeAppLinkPreview({ notes: { providers: [{ kind: 'AwaitsConfirmation' }, { kind: 6 }] } }).notes.providers;
    const clients = normalizeAppLinkClients({ clients: [{ revocationDeliverable: false }, {}] }).clients;

    expect(kinds.map((entry) => entry.kind)).toEqual(['AwaitsConfirmation', 'AwaitsConfirmation']);
    expect(clients.map((client) => client.revocationDeliverable)).toEqual([false, true]);
    expect(normalizeAppLinkPreview({ sourceAddress: 'https://hub.example.com' }).sourceAddress).toBe('https://hub.example.com');
    expect(normalizeAppLinkPreview({}).sourceAddress).toBe('');
  });

  it('fills missing lists and a missing notes object', () => {
    const status = normalizeAppLinkStatus({ state: 'Active' });

    expect(status.notes).toEqual({ providers: [], defaultNotUsable: null, defaultNow: null, defaultQuestion: null, defaultInCloud: false, skippedModels: [], switchedOffModels: [], onlyAtSource: [], keptUntilShared: [], addressChanges: [] });
    expect(status.sourceName).toBeNull();
    expect(normalizeAppLinkClients({}).clients).toEqual([]);
  });
});
