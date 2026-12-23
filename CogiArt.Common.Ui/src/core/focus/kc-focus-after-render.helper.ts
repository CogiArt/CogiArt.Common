// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Moves the focus once the view is rendered again, for a part that has just opened or closed.
 * @param injector - The injector of the component whose view changes
 * @param root - Where to look for the target
 * @param selector - The first element that gets the focus; nothing happens when there is none
 */
import { afterNextRender, Injector } from '@angular/core';

export function focusAfterRender(injector: Injector, root: HTMLElement, selector: string): void {
  afterNextRender(() => root.querySelector<HTMLElement>(selector)?.focus(), { injector });
}
