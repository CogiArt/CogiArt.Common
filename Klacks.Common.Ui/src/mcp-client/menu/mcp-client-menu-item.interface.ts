// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One entry of the actions menu (kc-mcp-client-actions-menu): what it does, its text as an i18n key with its parameters, its icon,
 * whether it can be chosen now, whether it destroys something and the class that names it for styles and tests.
 */
import { IconDefinition } from '@fortawesome/free-solid-svg-icons';

export interface McpClientMenuItem {
  readonly action: string;
  readonly labelKey: string;
  readonly labelParams: Readonly<Record<string, string>>;
  readonly icon: IconDefinition;
  readonly disabled: boolean;
  readonly danger: boolean;
  readonly className: string;
}
