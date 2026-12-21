// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { UiLanguage } from './ui-language.type';

export interface KcLanguageHooks {
  changed(language: UiLanguage): void;
}
