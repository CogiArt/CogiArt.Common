// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * How the owner signs in, as far as texts have to know: with a sign-in of the app itself, at the house, or with an emergency link
 * into an app that signs in at the house.
 */
export const KcSessionKindValue = { OWN: 'Own', HOUSE: 'House', EMERGENCY_LINK: 'EmergencyLink' } as const;
