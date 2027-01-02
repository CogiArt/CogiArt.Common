// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Turns the answers of the AppLink routes into what the cards work with: enum values become names, missing lists become empty.
 * @param wire - The answer as the API sent it
 */
import { AppLinkAppChoice } from './app-link-app-choice.interface';
import {
  APP_LINK_CLIENT_STATES,
  APP_LINK_ENTRY_KINDS,
  APP_LINK_LINK_STATES,
  APP_LINK_PROBLEMS,
} from './app-link-names.constants';
import { appLinkName } from './app-link-name.helper';
import { AppLinkDefaultQuestion } from './app-link-default-question.interface';
import { AppLinkClientList } from './app-link-client-list.interface';
import { AppLinkNotes } from './app-link-notes.interface';
import { AppLinkPreview } from './app-link-preview.interface';
import { AppLinkStatus } from './app-link-status.interface';

type Wire = Readonly<Record<string, unknown>>;

const objectOf = (value: unknown): Wire => (typeof value === 'object' && value !== null ? (value as Wire) : {});
const listOf = (value: unknown): readonly Wire[] => (Array.isArray(value) ? value.map(objectOf) : []);
const textsOf = (value: unknown): readonly string[] => (Array.isArray(value) ? value.map(textOf) : []);
const textOf = (value: unknown): string => (typeof value === 'string' ? value : '');
const textOrNull = (value: unknown): string | null => (typeof value === 'string' ? value : null);

function questionOf(value: unknown): AppLinkDefaultQuestion | null {
  const question = objectOf(value);
  const modelId = textOf(question['modelId']);
  return modelId === '' ? null : { modelId, name: textOf(question['name']), ownName: textOf(question['ownName']), ownOff: question['ownOff'] === true, provider: textOf(question['provider']), host: textOf(question['host']) };
}

function notesOf(value: unknown): AppLinkNotes {
  const notes = objectOf(value);
  return {
    providers: listOf(notes['providers']).map((entry) => ({
      providerId: textOf(entry['providerId']),
      providerName: textOf(entry['providerName']),
      kind: appLinkName(entry['kind'], APP_LINK_ENTRY_KINDS, 'NotAccepted'),
      baseUrl: textOrNull(entry['baseUrl']),
    })),
    defaultNotUsable: textOrNull(notes['defaultNotUsable']),
    defaultNow: textOrNull(notes['defaultNow']),
    defaultQuestion: questionOf(notes['defaultQuestion']),
    defaultInCloud: notes['defaultInCloud'] === true,
    skippedModels: textsOf(notes['skippedModels']),
    switchedOffModels: textsOf(notes['switchedOffModels']),
    onlyAtSource: textsOf(notes['onlyAtSource']),
    keptUntilShared: textsOf(notes['keptUntilShared']),
    addressChanges: listOf(notes['addressChanges']).map((change) => ({
      providerName: textOf(change['providerName']),
      oldAddress: textOf(change['oldAddress']),
      newAddress: textOf(change['newAddress']),
      changedUtc: textOf(change['changedUtc']),
    })),
  };
}

export function normalizeAppLinkStatus(wire: unknown): AppLinkStatus {
  const status = objectOf(wire);
  return {
    state: appLinkName(status['state'], APP_LINK_LINK_STATES, 'None'),
    sourceName: textOrNull(status['sourceName']),
    sourceAddress: textOrNull(status['sourceAddress']),
    lastCheckUtc: textOrNull(status['lastCheckUtc']),
    lastSuccessUtc: textOrNull(status['lastSuccessUtc']),
    problem: appLinkName(status['problem'], APP_LINK_PROBLEMS, 'None'),
    notes: notesOf(status['notes']),
    missingSections: textsOf(status['missingSections']),
    profileName: textOrNull(status['profileName']),
    pictureVersion: textOrNull(status['pictureVersion']),
    ...(listOf(status['resting']).length === 0
      ? {}
      : { resting: listOf(status['resting']).map((entry) => ({ providerId: textOf(entry['providerId']), name: textOf(entry['name']), host: textOf(entry['host']) })) }),
  };
}

export function normalizeAppLinkPreview(wire: unknown): AppLinkPreview {
  const preview = objectOf(wire);
  return {
    contentTag: textOf(preview['contentTag']),
    sourceName: textOf(preview['sourceName']),
    sourceAddress: textOf(preview['sourceAddress']),
    notes: notesOf(preview['notes']),
  };
}

function appChoicesOf(value: unknown): { appChoices?: AppLinkAppChoice[] } {
  const choices = listOf(value)
    .map((choice) => ({ kind: textOf(choice['kind']), name: textOf(choice['name']) }))
    .filter((choice) => choice.kind !== '' && choice.name !== '');
  return choices.length > 0 ? { appChoices: choices } : {};
}

export function normalizeAppLinkClients(wire: unknown): AppLinkClientList {
  const list = objectOf(wire);
  return {
    locked: list['locked'] === true,
    linked: list['linked'] === true,
    clients: listOf(list['clients']).map((client) => ({
      id: textOf(client['id']),
      label: textOf(client['label']),
      state: appLinkName(client['state'], APP_LINK_CLIENT_STATES, 'Revoked'),
      createdUtc: textOf(client['createdUtc']),
      codeExpiresUtc: textOrNull(client['codeExpiresUtc']),
      lastUsedUtc: textOrNull(client['lastUsedUtc']),
      revokedUtc: textOrNull(client['revokedUtc']),
      revocationDeliverable: client['revocationDeliverable'] !== false,
      sharedSections: textsOf(client['sharedSections']),
      ...(client['signIn'] === true ? { signIn: true } : {}),
      ...(textsOf(client['maskKinds']).length > 0 ? { maskKinds: textsOf(client['maskKinds']), masks: client['masks'] === true } : {}),
      ...(textsOf(client['unconfirmedMaskKinds']).length > 0 ? { unconfirmedMaskKinds: textsOf(client['unconfirmedMaskKinds']) } : {}),
      ...(textOf(client['aboutMeApp']) ? { aboutMeApp: textOf(client['aboutMeApp']) } : {}),
    })),
    offeredSharedSections: textsOf(list['offeredSharedSections']),
    offersSignIn: list['offersSignIn'] === true,
    ...(list['ownProof'] === true ? { ownProof: true } : {}),
    ...appChoicesOf(list['appChoices']),
  };
}
