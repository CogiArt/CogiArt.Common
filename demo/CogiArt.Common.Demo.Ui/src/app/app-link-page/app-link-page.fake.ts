// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Stand-in for the library's AppLink data service: it answers the fixed sample data at once and calls no server.
 * @param search - The query string of the page address; its state picks the linked card's answer
 */
import { of } from 'rxjs';
import { DataAppLinkService, normalizeAppLinkClients, normalizeAppLinkPreview, normalizeAppLinkStatus } from '@cogiart/common/app-link';
import { APP_LINK_PAGE_CLIENTS, APP_LINK_PAGE_CODE, APP_LINK_PAGE_PREVIEW, APP_LINK_PAGE_STATUS } from './app-link-page.constants';
import { parseAppLinkPageParams } from './app-link-page-params.helper';

export function fakeAppLinkData(search: string): Partial<DataAppLinkService> {
  const status = APP_LINK_PAGE_STATUS[parseAppLinkPageParams(search).state];
  return {
    clients: () => of(normalizeAppLinkClients(APP_LINK_PAGE_CLIENTS)),
    createCode: () => of(APP_LINK_PAGE_CODE),
    revoke: () => of(undefined),
    status: () => of(normalizeAppLinkStatus(status)),
    refresh: () => of(normalizeAppLinkStatus(status)),
    preview: () => of(normalizeAppLinkPreview(APP_LINK_PAGE_PREVIEW)),
    connect: () => of(normalizeAppLinkStatus(APP_LINK_PAGE_STATUS.preview)),
    apply: () => of(normalizeAppLinkStatus(APP_LINK_PAGE_STATUS.active)),
    disconnect: () => of(undefined),
  };
}
