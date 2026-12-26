// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** KcBarContent sorted into the places of the bar. */
import { KcBarButton, KcBarContent, KcBarItem, KcBarPlace, KcBarStatus } from './kc-bar-content.interface';

export interface KcBarView {
  readonly fieldButtons: readonly KcBarButton[];
  readonly trailingButtons: readonly KcBarButton[];
  readonly lineStatus: readonly KcBarStatus[];
  readonly belowStatus: readonly KcBarStatus[];
  readonly items: readonly KcBarItem[];
  readonly line: boolean;
}

export function kcBarView(content: KcBarContent): KcBarView {
  const buttons = (place: KcBarPlace) => (content.buttons ?? []).filter((button) => button.place === place);
  const status = (place: KcBarStatus['place']) => (content.status ?? []).filter((line) => line.place === place);
  return {
    fieldButtons: buttons('field'),
    trailingButtons: buttons('trailing'),
    lineStatus: status('line'),
    belowStatus: status('below'),
    items: content.items ?? [],
    line: content.itemsLayout === 'line',
  };
}
