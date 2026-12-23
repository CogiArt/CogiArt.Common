// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The names of the API's enums in the order of their C# declaration, which is also the number the API sends when the app has
 * no string converter for enums.
 */
import { AppLinkClientState } from './app-link-client-state.type';
import { AppLinkEntryKind } from './app-link-entry-kind.type';
import { AppLinkLinkState } from './app-link-link-state.type';
import { AppLinkPictureState } from './app-link-picture-state.type';
import { AppLinkProblem } from './app-link-problem.type';

export const APP_LINK_PICTURE_STATES: readonly AppLinkPictureState[] = ['None', 'Present', 'ReconnectNeeded'];
export const APP_LINK_LINK_STATES: readonly AppLinkLinkState[] = ['None', 'Preview', 'Active', 'Revoked'];
export const APP_LINK_PROBLEMS: readonly AppLinkProblem[] = ['None', 'Unreachable', 'Refused', 'Unreadable', 'ReconnectNeeded', 'ApplyFailed'];
export const APP_LINK_ENTRY_KINDS: readonly AppLinkEntryKind[] = ['Shared', 'Replaces', 'OnlyHere', 'AddressRefused', 'Removed', 'NotAccepted', 'AwaitsConfirmation'];
export const APP_LINK_CLIENT_STATES: readonly AppLinkClientState[] = ['Waiting', 'Active', 'Revoked'];
