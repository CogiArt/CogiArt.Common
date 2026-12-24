// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The words one part of the shared settings is named with where the owner agrees to share them.
 * @param section - A section of the shared settings, as the API names it
 */
export const appLinkPartKey = (section: string): string => `app-link.clients.part.${section}`;
