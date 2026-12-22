// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faCopy, faCheck, faEyeSlash, faLinkSlash, faRotate } from '@fortawesome/free-solid-svg-icons';

export const APP_LINK_ICONS = {
  copy: faCopy,
  copied: faCheck,
  hide: faEyeSlash,
  revoke: faLinkSlash,
  reload: faRotate,
} as const;
